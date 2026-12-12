import xatlas, numpy as np, sys
data=np.load(sys.argv[1])
atlas=xatlas.Atlas()
atlas.add_mesh(data['v'],data['f'])
pack=xatlas.PackOptions()
pack.resolution=2048
pack.padding=4
pack.rotate_charts=True
atlas.generate(pack_options=pack)
mapping,indices,uv=atlas[0]
assert np.array_equal(mapping[indices],data['f'])
print('Atlas',atlas.width,atlas.height,atlas.chart_count,atlas.utilization,flush=True)
np.save(sys.argv[2],uv[indices].reshape(-1,2))
