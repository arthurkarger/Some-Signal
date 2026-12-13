import xatlas, numpy as np, sys

data = np.load(sys.argv[1])
atlas = xatlas.Atlas()
atlas.add_mesh(data["v"], data["f"])
pack = xatlas.PackOptions()
pack.resolution = 4096
pack.padding = 7
pack.rotate_charts = True
atlas.generate(pack_options=pack)
mapping, indices, uv = atlas[0]
assert np.array_equal(mapping[indices], data["f"])
print("Atlas", atlas.width, atlas.height, atlas.chart_count, atlas.utilization, flush=True)
np.save(sys.argv[2], uv[indices].reshape(-1, 2))
