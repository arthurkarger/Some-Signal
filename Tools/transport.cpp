// Linear transport for the six independently controlled emitters in Relay
// House. Centimetre-scale irradiance cache, geometry intersections in metres
// (Blender Z up).
#include <algorithm>
#include <array>
#include <cmath>
#include <embree4/rtcore.h>
#include <fstream>
#include <iostream>
#include <omp.h>
#include <stdexcept>
#include <vector>
using namespace std;
constexpr float pi = 3.14159265359f;
constexpr int lights = 6, side = 2048, pixels = side * side;
struct V {
  float x, y, z;
  V operator+(V b) const { return {x + b.x, y + b.y, z + b.z}; }
  V operator-(V b) const { return {x - b.x, y - b.y, z - b.z}; }
  V operator*(float s) const { return {x * s, y * s, z * s}; }
  V operator*(V b) const { return {x * b.x, y * b.y, z * b.z}; }
  void operator+=(V b) { *this = *this + b; }
};
float dot(V a, V b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
V cross(V a, V b) {
  return {a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x};
}
V unit(V a) { return a * (1 / sqrtf(max(1e-24f, dot(a, a)))); }
struct Vertex {
  V p;
  float u, v, s, t;
};
struct Face {
  float mat, metal, emitter, shade, cloth, green, dial;
  Vertex a, b, c;
};
struct Source {
  V p;
  float r, h, flux;
  V rgb;
};
struct Pixel {
  int id = -1;
  float u, v;
};
using Power = array<float, lights>;
using Light = array<V, lights>;
template <class T> vector<T> readFile(const string &path) {
  ifstream f(path, ios::binary | ios::ate);
  if (!f || f.tellg() % sizeof(T))
    throw runtime_error(path);
  vector<T> out(f.tellg() / sizeof(T));
  f.seekg(0);
  f.read((char *)out.data(), out.size() * sizeof(T));
  return out;
}
template <class T> void save(const string &path, const vector<T> &xs) {
  ofstream out(path, ios::binary);
  if (!out.write((char *)xs.data(), xs.size() * sizeof(T)))
    throw runtime_error(path);
  cerr << path << " ready " << omp_get_wtime() << endl;
}
auto faces = readFile<Face>("mesh.bin");
auto tex = readFile<V>("albedo.bin");
auto bulbs = readFile<Source>("sources.bin");
vector<V> normal;
RTCDevice device;
RTCScene scene;
void prepare() {
  device = rtcNewDevice(nullptr);
  scene = rtcNewScene(device);
  rtcSetSceneFlags(scene, RTC_SCENE_FLAG_ROBUST);
  auto geo = rtcNewGeometry(device, RTC_GEOMETRY_TYPE_TRIANGLE);
  V *vs = (V *)rtcSetNewGeometryBuffer(geo, RTC_BUFFER_TYPE_VERTEX, 0,
                                       RTC_FORMAT_FLOAT3, 12, faces.size() * 3);
  unsigned *is = (unsigned *)rtcSetNewGeometryBuffer(
      geo, RTC_BUFFER_TYPE_INDEX, 0, RTC_FORMAT_UINT3, 12, faces.size());
  int k = 0;
  for (auto &f : faces) {
    normal.push_back(unit(cross(f.b.p - f.a.p, f.c.p - f.a.p)));
    // The shade is the extended emitter. Leave its brass cage in the
    // acceleration structure.
    for (auto &v : {f.a, f.b, f.c}) {
      vs[k] = f.shade ? f.a.p : v.p;
      is[k] = k;
      ++k;
    }
  }
  rtcCommitGeometry(geo);
  rtcAttachGeometry(scene, geo);
  rtcReleaseGeometry(geo);
  rtcCommitScene(scene);
}
RTCRay ray(V o, V d, float dist) {
  return {o.x, o.y, o.z, .00014f, d.x, d.y, d.z, 0.f, dist, ~0u, 0, 0};
}
bool visible(V p, V d, float dist) {
  RTCRay r = ray(p, d, dist - .00035f);
  rtcOccluded1(scene, &r);
  return r.tfar >= 0;
}
Pixel trace(V p, V d, float &limit) {
  RTCRayHit h{};
  h.ray = ray(p, d, limit);
  h.hit.geomID = RTC_INVALID_GEOMETRY_ID;
  rtcIntersect1(scene, &h);
  if (h.hit.geomID == RTC_INVALID_GEOMETRY_ID)
    return {};
  limit = h.ray.tfar;
  return {(int)h.hit.primID, h.hit.u, h.hit.v};
}
V point(Pixel p) {
  const Face &f = faces[p.id];
  return f.a.p * (1 - p.u - p.v) + f.b.p * p.u + f.c.p * p.v;
}
V albedo(Pixel p) {
  const Face &f = faces[p.id];
  float w = 1 - p.u - p.v;
  int x = int(floorf(512 * (f.a.u * w + f.b.u * p.u + f.c.u * p.v))) & 511;
  int y = int(floorf(512 * (f.a.v * w + f.b.v * p.u + f.c.v * p.v))) & 511;
  return tex[(int(f.mat) * 512 + y) * 512 + x];
}
vector<Pixel> raster(int n) {
  vector<Pixel> map(n * n);
  int overlaps = 0, valid = 0;
  for (int i = 0; i < (int)faces.size(); i++) {
    auto &f = faces[i];
    if (f.shade)
      continue;
    float ax = n * f.a.s - .5f, ay = n * f.a.t - .5f, bx = n * f.b.s - .5f,
          by = n * f.b.t - .5f, cx = n * f.c.s - .5f, cy = n * f.c.t - .5f;
    float det = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
    if (abs(det) < 1e-9)
      continue;
    for (int y = max(0, (int)ceil(min({ay, by, cy})));
         y <= min(n - 1, (int)max({ay, by, cy})); y++)
      for (int x = max(0, (int)ceil(min({ax, bx, cx})));
           x <= min(n - 1, (int)max({ax, bx, cx})); x++) {
        float u = ((x - ax) * (cy - ay) - (y - ay) * (cx - ax)) / det;
        float v = ((y - ay) * (bx - ax) - (x - ax) * (by - ay)) / det;
        if (min({u, v, 1 - u - v}) < 0)
          continue;
        Pixel &out = map[y * n + x];
        if (out.id >= 0) {
          if (min({u, v, 1 - u - v}) > .0001)
            overlaps++;
        } else
          valid++;
        out = {i, u, v};
      }
  }
  cerr << "UV2 " << n << " covered " << valid << " overlaps " << overlaps
       << endl;
  if (valid < .42 * n * n || overlaps > .0001 * n * n)
    throw runtime_error("Invalid UV2");
  return map;
}
float phase(unsigned k) {
  k ^= k >> 16;
  k *= 0x7feb352du;
  k ^= k >> 15;
  k *= 0x846ca68bu;
  k ^= k >> 16;
  return (k >> 8) * (2 * pi / 16777216.f);
}
// Stratified finite source samples. Each sconce has a frosted cylindrical
// diffuser. Radiant exitance is normalized to rated luminous flux, with unity
// spherical mean.
V offset(int l, int j, int count, float a) {
  const Source &b = bulbs[l];
  float s = (j + .5f) / count;
  if (l == 5)
    return {b.r * (2 * s - 1), 0,
            b.h * (2 * (float(j * 37 % count) + .5f) / count - 1)};
  float theta = a + 2.39996323f * j;
  return {b.r * cosf(theta), b.r * sinf(theta), b.h * (2 * s - 1)};
}
float channel(V p, V n, int l, int count, float a) {
  auto &b = bulbs[l];
  V L = b.p - p;
  float d2 = dot(L, L);
  if (dot(n, L) < -b.r - b.h || (l == 5 && L.y <= 0))
    return 0;
  if (d2 > 16)
    count = max(8, count / 4);
  else if (d2 > 6)
    count = max(12, count / 2);
  float sum = 0;
  for (int j = 0; j < count; j++) {
    V to = L + offset(l, j, count, a);
    float r2 = dot(to, to), dist = sqrtf(max(1.e-8f, r2));
    V dir = to * (1 / dist);
    float cosine = dot(n, dir);
    if (cosine <= 0 || !visible(p, dir, dist))
      continue;
    // Analytic broad opal photometry, and a Lambert aperture for the exterior.
    float angular = l == 5 ? 4 * max(0.f, dir.y)
                           : (l < 3 ? 1.11f - .33f * dir.z * dir.z : 1.f);
    sum += cosine * angular / max(r2, .65f * b.r * b.r);
  }
  return sum * b.flux / (count * 4 * pi * pi * 40);
}
void direct(int n, int begin, int end) {
  auto chart = raster(n);
  int stride = end - begin;
  vector<float> energy(size_t(n) * n * (stride + 1));
  double start = omp_get_wtime();
#pragma omp parallel for schedule(dynamic, 512)
  for (int k = 0; k < n * n; k++) {
    Pixel q = chart[k];
    if (q.id < 0)
      continue;
    V normalWS = normal[q.id], p = point(q) + normalWS * .00045f;
    auto dest = energy.data() + k * (stride + 1);
    dest[stride] = 1;
    for (int l = begin; l < end; l++)
      dest[l - begin] =
          channel(p, normalWS, l, l == 5 ? 256 : 128, phase(k + 983 * l));
  }
  cerr << "Direct seconds " << omp_get_wtime() - start << endl;
  save("direct" + to_string(begin) + ".bin", energy);
}
vector<Pixel> chart;
int lookup(Pixel q) {
  if (q.id < 0)
    return -1;
  const Face &f = faces[q.id];
  float w = 1 - q.u - q.v;
  int x =
      clamp(int(side * (f.a.s * w + f.b.s * q.u + f.c.s * q.v)), 0, side - 1);
  int y =
      clamp(int(side * (f.a.t * w + f.b.t * q.u + f.c.t * q.v)), 0, side - 1);
  int j = y * side + x;
  if (chart[j].id == q.id)
    return j;
  // Keep lookup on the same surface even at UV seams and small bevels.
  float best = .0036f;
  int result = -1;
  V p = point(q);
  for (int k :
       {0, 1, -1, side, -side, side - 1, side + 1, 1 - side, -1 - side}) {
    int index = j + k;
    if (index < 0 || index >= pixels)
      continue;
    Pixel h = chart[index];
    if (h.id < 0)
      continue;
    if (h.id == q.id)
      return index;
    if (faces[h.id].mat != f.mat || dot(normal[h.id], normal[q.id]) < .72f)
      continue;
    V off = p - point(h);
    float d2 = dot(off, off);
    if (d2 < best && abs(dot(off, normal[q.id])) < .007f) {
      best = d2;
      result = index;
    }
  }
  return result;
}
V emitted(Pixel q) {
  auto &f = faces[q.id];
  if (f.green)
    return albedo(q) * .65f;
  if (f.dial)
    return albedo(q) * .22f;
  if (f.emitter == 5)
    return albedo(q) * .28f;
  return {};
}
constexpr int rays = 256;
void indirect() {
  double start = omp_get_wtime();
  vector<int> links(size_t(pixels) * rays, -1);
  vector<Light> direct(pixels), bounce(pixels), total(pixels), next(pixels);
  vector<array<float, 4>> bent(pixels);
  vector<V> rho(pixels);
#pragma omp parallel for schedule(dynamic, 256)
  for (int i = 0; i < pixels; i++) {
    auto q = chart[i];
    if (q.id < 0)
      continue;
    auto &face = faces[q.id];
    V n = normal[q.id], p = point(q) + n * .00045f;
    rho[i] = albedo(q) * ((1 - face.metal) * .96f);
    for (int l = 0; l < lights; l++) {
      direct[i][l] = bulbs[l].rgb * channel(p, n, l, 128, phase(i + 983 * l));
      bounce[i][l] = direct[i][l] * rho[i];
      if (face.emitter == l && l != 5)
        bounce[i][l] += emitted(q);
    }
    V x = unit(cross(n, abs(n.z) > .92f ? V{0, 1, 0} : V{0, 0, 1})),
      y = cross(n, x);
    float a = phase(i), visibility = 0;
    V bentDir{};
    for (int j = 0; j < rays; j++) {
      float r = (j + .5f) / rays, t = a + j * 2.39996323f;
      V d = x * (sqrtf(r) * cosf(t)) + y * (sqrtf(r) * sinf(t)) +
            n * sqrtf(1 - r);
      float distance = 25;
      Pixel h = trace(p, d, distance);
      float v = 1 - powf(max(0.f, 1 - distance / .19f), 2);
      bentDir += d * v;
      visibility += v;
      if (h.id >= 0 && (dot(normal[h.id], d) < 0 || faces[h.id].cloth))
        links[size_t(i) * rays + j] = lookup(h);
    }
    V b = unit(bentDir);
    bent[i] = {b.x, b.z, b.y, visibility / rays};
  }
  save("bent.bin", bent);
  save("primary.bin", direct);
  cerr << "Cached visibility seconds " << omp_get_wtime() - start << endl;
  for (int order = 1; order <= 7; order++) {
    double energy = 0;
#pragma omp parallel for schedule(dynamic, 256) reduction(+ : energy)
    for (int i = 0; i < pixels; i++) {
      if (chart[i].id < 0)
        continue;
      Light sum{};
      for (int j = 0; j < rays; j++) {
        int k = links[size_t(i) * rays + j];
        if (k < 0)
          continue; // Unoccluded sample leaving the building or a backface.
        for (int l = 0; l < lights; l++)
          sum[l] += bounce[k][l];
      }
      for (int l = 0; l < lights; l++) {
        V e = sum[l] * (1.f / rays);
        total[i][l] += e;
        next[i][l] = e * rho[i];
        energy += dot(e, V{.2126f, .7152f, .0722f});
      }
    }
    bounce.swap(next);
    cerr << "Bounce " << order << " integrated Y " << energy << endl;
  }
  save("indirect.bin", total);
}
vector<Light> radiance;
void prepareCache() {
  auto diffuse = readFile<Light>("primary.bin");
  auto gi = readFile<Light>("indirect.bin");
  radiance.resize(pixels);
  for (int i = 0; i < pixels; i++) {
    auto q = chart[i];
    if (q.id < 0)
      continue;
    auto &face = faces[q.id];
    V r = albedo(q) * (.96f * (1 - face.metal));
    for (int l = 0; l < lights; l++) {
      radiance[i][l] = (diffuse[i][l] + gi[i][l]) * r;
      if (face.emitter == l)
        radiance[i][l] += emitted(q);
    }
  }
}
Light reflected(V position, V d, float &dist) {
  Pixel h = trace(position, d, dist);
  if (h.id < 0 || (dot(normal[h.id], d) > 0 && !faces[h.id].cloth))
    return {};
  int k = lookup(h);
  return k >= 0 ? radiance[k] : Light{};
}
void probes() {
  // Extra samples near the aperture, desk and L junction.
  vector<V> positions;
  for (float z : {.40f, 1.12f, 1.62f, 2.08f})
    for (float off : {-.38f, .38f}) {
      for (float y : {.48f, 1.28f, 2.08f, 2.65f, 3.28f, 4.08f, 4.88f, 5.44f,
                      5.99f, 6.47f, 6.95f, 7.39f, 7.91f, 8.36f, 8.86f})
        positions.push_back({off, y, z});
      for (float x :
           {.82f, 1.22f, 1.96f, 2.76f, 3.49f, 4.12f, 4.86f, 5.66f, 6.18f})
        positions.push_back({x, 8.36f + off, z});
    }
  constexpr int samples = 2048;
  struct Probe {
    V origin;
    float valid;
    Light sh[4];
  };
  vector<Probe> result(positions.size());
#pragma omp parallel for schedule(dynamic)
  for (size_t k = 0; k < positions.size(); k++) {
    auto &out = result[k];
    out.origin = positions[k];
    // Offset the two samples inside the front edge of the radio cabinet.
    if (out.origin.x < 0 && out.origin.y > 5.31f && out.origin.y < 6.56f &&
        out.origin.z < 1.35f)
      out.origin.x = -.23f;
    int back = 0;
    for (int j = 0; j < samples; j++) {
      float z = 1 - 2 * (j + .5f) / samples, r = sqrtf(1 - z * z),
            a = j * 2.39996323f;
      V d = {r * cosf(a), r * sinf(a), z};
      float dist = 20;
      auto p = trace(out.origin, d, dist);
      if (p.id < 0 || (dot(d, normal[p.id]) > 0 && !faces[p.id].cloth)) {
        back++;
        continue;
      }
      int h = lookup(p);
      if (h < 0)
        continue;
      for (int l = 0; l < lights; l++) {
        V rgb = radiance[h][l] * (1.f / samples);
        out.sh[0][l] += rgb;
        out.sh[1][l] += rgb * (2 * d.x);
        out.sh[2][l] += rgb * (2 * d.z);
        out.sh[3][l] += rgb * (2 * d.y);
      }
    }
    out.valid = 1 - float(back) / samples;
  }
  save("probes.bin", result);
  // Cubemap radiance excludes the luminous glass, which the direct GGX term
  // already evaluates. Capture the diffuse scene seen by each box probe.
  int w = 1024, h = w / 2;
  for (auto p : {V{0, 3.16, 1.38}, V{0, 7.92, 1.38}, V{4.21, 8.36, 1.38}}) {
    vector<Light> panorama(w * h);
#pragma omp parallel for schedule(dynamic)
    for (int j = 0; j < h; j++)
      for (int i = 0; i < w; i++) {
        for (int s = 0; s < 4; s++) {
          float theta = (i + .25f + .5f * (s % 2)) * 2 * pi / w - pi;
          float phi = pi * (.5f - (j + .25f + .5f * (s / 2)) / h);
          V d = {sinf(theta) * cosf(phi), cosf(theta) * cosf(phi), sinf(phi)};
          float dist = 24;
          auto value = reflected(p, d, dist);
          for (int l = 0; l < lights; l++)
            panorama[j * w + i][l] += value[l] * .25f;
        }
      }
    save(p.x > 1   ? "Gallery.bin"
         : p.y > 5 ? "Bend.bin"
                   : "Entry.bin",
         panorama);
  }
}
// Prefilter the six diffuse-scene radiance fields and their sum. 512x256
// latitude-longitude maps, with one GGX roughness level per hardware mip.
void prefilter() {
  for (string name : {"Entry", "Bend", "Gallery"}) {
    auto map = readFile<Light>(name + ".bin");
    vector<unsigned char> output;
    for (int level = 0; level < 10; level++) {
      int w = max(1, 512 >> level), h = max(1, 256 >> level);
      float rough = min(1.f, level / 6.f), a2 = powf(rough, 4);
      int samples = level == 0 ? 4 : level == 1 ? 64 : level == 2 ? 192 : 512;
      vector<Light> filtered(w * h);
#pragma omp parallel for schedule(dynamic, 64)
      for (int k = 0; k < w * h; k++) {
        if (level == 0) {
          int start = (511 - 2 * (k / w)) * 1024 + 2 * (k % w);
          for (auto d : {0, 1, -1024, -1023})
            for (int l = 0; l < lights; l++)
              filtered[k][l] += map[start + d][l] * .25f;
          continue;
        }
        float t = ((k % w) + .5f) * 2 * pi / w - pi,
              lat = pi * (((k / w) + .5f) / h - .5f);
        V n = {sinf(t) * cosf(lat), cosf(t) * cosf(lat), sinf(lat)};
        V x = {cosf(t), -sinf(t), 0}, y = cross(n, x);
        float total = 0;
        for (int j = 0; j < samples; j++) {
          float u = (j + .5f) / samples, angle = j * 2.39996323f;
          float nh = sqrtf((1 - u) / (1 + (a2 - 1) * u));
          float nl = 2 * nh * nh - 1;
          if (nl <= 0)
            continue;
          float r = sqrtf(max(0.f, 1 - nl * nl));
          V d = x * (r * cosf(angle)) + y * (r * sinf(angle)) + n * nl;
          int col = int((atan2f(d.x, d.y) / (2 * pi) + .5f) * 1024) & 1023;
          int row = clamp(int((.5f - asinf(clamp(d.z, -1.f, 1.f)) / pi) * 512),
                          0, 511);
          const Light &tap = map[row * 1024 + col];
          for (int l = 0; l < lights; l++)
            filtered[k][l] += tap[l] * nl;
          total += nl;
        }
        for (V &v : filtered[k])
          v = v * (1 / total);
      }
      for (int l = 0; l <= lights; l++)
        for (auto &p : filtered) {
          V c{};
          if (l < lights)
            c = p[l];
          else
            for (V v : p)
              c += v;
          for (float value : {c.x, c.y, c.z})
            output.push_back((unsigned char)clamp(
                log2f(1 + 64 * value) * (255.f / 9.f) + .5f, 0.f, 255.f));
          output.push_back(255);
        }
    }
    save(name + ".bytes", output);
  }
}

int main(int argc, char **argv) {
  if (bulbs.size() != lights || faces.empty())
    return 2;
  prepare();
  string pass = argc > 1 ? argv[1] : "all";
  chart = raster(side);
  if (pass == "all" || pass == "indirect")
    indirect();
  if (pass == "all" || pass == "reflection") {
    prepareCache();
    probes();
  }
  if (pass == "all" || pass == "direct") {
    direct(4096, 0, 4);
    direct(2048, 4, 6);
  }
  if (pass == "all" || pass == "prefilter")
    prefilter();
  rtcReleaseScene(scene);
  rtcReleaseDevice(device);
}
