# SOME SIGNAL — 0.1.0
Static first-person corridor, inspired by the atmosphere of P.T. (not a reproduction).
## Run
Open this repository root in Unity Hub using Unity 6000.0.83f1 (3D Built-in). On first import the editor generates and opens Assets/Generated/Corridor.unity. Press Play. WASD, mouse, Esc releases cursor; click to recapture. No loops, anomalies, enemies or interactions.
If necessary use Some Signal > Generate corridor (replaces only the generated scene).
## Blender
Blender 3.6+ recommended. From repo root:
`blender -b -t 2 --python Tools/build_models.py`
This creates the original FBX props in Assets/Art/Models and a .blend source outside Assets. In Unity use Some Signal > Generate corridor after import. Without Blender, the editor creates simplified fallback props so the layout remains playable. No third-party textures or copyrighted P.T. assets are included.
The GitHub Actions Blender job exports the models as a downloadable artifact; copy its FBX files into Assets/Art/Models before regenerating.
## Graphics
Original procedural color/normal textures generated offline by the editor, 1024 px, mipmaps, compression, shared materials, opaque geometry, simple box collision, bounded local lights and one shadowed light. Lighting is static in behavior but not baked by default. Built-in pipeline selected to avoid requiring external packages for this first prototype; URP migration is possible later.
References: https://www.bfi.org.uk/features/pt-10-years-hideo-kojima-guillermo-del-toros-horror-micro-masterpiece and https://www.silenthillmemories.net/silent_hills/pt_walkthrough_en.htm
## Validation
Unity and Blender execution must be verified on a machine with those programs. No measured FPS or visual quality guarantee.

## Android
APK builds run in arthurkarger/Evergrove-unityport, workflow Build Some Signal APK. Left touch area moves; right area looks. Package com.somesignal.game; landscape. The CI reuses the existing signing key, without sharing the package identity with Footera. No Unity device test has been performed yet.
