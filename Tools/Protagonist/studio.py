from mathutils import Vector
import bpy as b


def studio(scene, D, view, quality):
    scene.render.engine = "CYCLES"
    scene.cycles.samples = quality
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 4
    scene.cycles.transparent_max_bounces = 14
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.world = b.data.worlds.new("Neutral sky")
    scene.world.color = (0.042, 0.055, 0.065)

    def aim(o, target):
        o.rotation_euler = (
            (Vector(target) - o.location).to_track_quat("-Z", "Y").to_euler()
        )

    def light(loc, target, energy, size, col):
        b.ops.object.light_add(type="AREA", location=loc)
        o = b.context.object
        o.data.energy = energy
        o.data.shape = "DISK"
        o.data.size = size
        o.data.color = col
        aim(o, target)

    light((-0.86, -0.94, 2.65), (0, 0, 1.46), 25, 0.69, (1, 0.87, 0.76))
    light((1.21, -1.04, 1.84), (0, 0, 1.48), 3, 1.31, (0.63, 0.80, 1))
    light((0.45, 0.63, 2.35), (0, 0, 1.30), 47, 0.95, (0.67, 0.85, 1))
    light((-1.2, 0.36, 1.3), (0, 0, 0.85), 26, 0.84, (1, 0.65, 0.44))
    light((0.17, -1.33, 0.5), (0, 0, 0.65), 8, 1.25, (0.87, 0.91, 1))
    light((-0.38, -1.73, 1.89), (0, -0.11, 1.677), 2.7, 0.116, (0.86, 0.96, 1))
    b.ops.mesh.primitive_plane_add(size=140, location=(0, 0, -0.001))
    floor = b.context.object
    mat = b.data.materials.new("Slate")
    mat.diffuse_color = (0.031, 0.039, 0.043, 1)
    floor.data.materials.append(mat)
    b.ops.mesh.primitive_plane_add(
        size=140, location=(0, 2, 3), rotation=(1.570796, 0, 0)
    )
    b.context.object.data.materials.append(mat)
    b.ops.object.camera_add()
    c = scene.camera = b.context.object
    c.data.lens = 79
    size = 2 if quality > 8 else 1
    loc, target, w, h = {
        "head": ((0.365, -1.055, 1.694), (0, -0.08, 1.623), 620, 680),
        "front": ((0, -1.26, 1.665), (0, -0.065, 1.55), 590, 690),
        "full": ((1.4, -4.25, 1.33), (0, -0.046, 0.927), 475, 940),
        "back": ((0.92, 4.39, 1.32), (0, -0.046, 0.927), 475, 940),
        "portrait": ((-0.514, -1.615, 1.675), (-0.012, -0.068, 1.503), 700, 856),
    }[view]
    c.location = loc
    aim(c, target)
    scene.render.resolution_x = w * size
    scene.render.resolution_y = h * size
    scene.render.resolution_percentage = 100
    scene.render.filepath = str(D / (view + ".png"))
    b.ops.render.render(write_still=True)
