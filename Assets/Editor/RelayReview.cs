using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Review the imported scene with the Android pipeline configuration. Nothing from
// this script ships in the player. Stills use SMAA since a single render has no TAA history.
static class RelayReview
{
    [MenuItem("Some Signal/Capture corridor")]
    public static void Capture()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
        {
            Debug.LogWarning("Review skipped because the editor has no graphics device");
            return;
        }
        var camera = Camera.main;
        if (!camera || !camera.TryGetComponent<RelayOptics>(out var optics)) return;
        var data = camera.GetUniversalAdditionalCameraData();
        var aa = data.antialiasing;
        var quality = data.antialiasingQuality;
        var original = camera.targetTexture;
        float fov = camera.fieldOfView;
        var pos = camera.transform.position;
        var rot = camera.transform.rotation;
        var previous = RenderTexture.active;
        var target = new RenderTexture(1536,710,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        var pixels = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
        var profile = optics.grade.sharedProfile;
        profile.TryGet<ColorAdjustments>(out var color);
        float exposure = color.postExposure.value;
        var circuit = optics.circuit;
        float savedRoomPower=circuit.roomPower;
        var saved = new float[6];
        for (int k=0;k<6;k++) saved[k]=circuit.GetLevel((RelayCircuit.Lamp)k);
        bool post = data.renderPostProcessing;
        string path = Path.GetFullPath("build/Review");
        try
        {
            Directory.CreateDirectory(path);
            if (!RenderPipeline.SupportsRenderRequest(camera,request))
            {
                Debug.LogWarning("Cannot render a review with this editor backend");
                return;
            }
            circuit.Bind();
            Shader.SetGlobalFloat("_RelayDebug",0);
            target.Create();
            camera.targetTexture = target;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            void Still(string name, Vector3 eye, Vector3 look)
            {
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look-eye));
                color.postExposure.value = optics.Meter(eye,camera.transform.forward);
                optics.UpdateReflection(camera);
                RenderPipeline.SubmitRenderRequest(camera,request);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
                pixels.Apply(false);
                File.WriteAllBytes(Path.Combine(path,name+".png"),pixels.EncodeToPNG());
                Debug.Log($"Relay review {name} EV {color.postExposure.value:F2} planar {Shader.GetGlobalFloat("_RelayValid")}");
            }
            Still("Entry",new Vector3(0,1.64f,1),new Vector3(0,1.64f,6));
            Still("StudyClosed",new Vector3(5.13f,1.64f,8.36f),new Vector3(6.6f,1.21f,8.36f));
            var door=Object.FindFirstObjectByType<CorridorWalk>().study;
            Still("Bath",new Vector3(1.23f,1.58f,4.68f),new Vector3(3.43f,1.13f,4.7f));
            Still("Rolltop",new Vector3(1.64f,1.57f,4.11f),new Vector3(3.01f,1.16f,5.6f));
            Still("Vanity",new Vector3(3.04f,1.61f,4.85f),new Vector3(2.28f,1.29f,3.48f));
            var house=Object.FindFirstObjectByType<HousePuzzle>();
            var band=house.sound.band.stations;
            var preview=RadioCampaign.Create(band,new Guid(1234,1,2,0,0,0,0,0,0,0,1));
            int clue=Array.FindIndex(band,s=>s.id==RadioCampaign.PictureStation);
            preview.Sample(preview.Center(clue),true,3);
            preview.Detach(preview.Picture);
            house.Restore(preview);
            var anchor=house.key.transform;
            Still("Key",anchor.position+anchor.forward*.54f+Vector3.up*.05f,anchor.position);
            Still("Frame",anchor.position+anchor.forward*1.21f+Vector3.up*.05f,anchor.position-Vector3.up*.74f);
            preview.Collect();
            preview.RecordDoors(false,true);
            house.Restore(preview);
            Still("BathOpen",new Vector3(-.36f,1.62f,4.7f),new Vector3(2.81f,1.29f,4.7f));
            house.Restore(RadioCampaign.Create(band,Guid.NewGuid()));
            StudyReview.Check(door);
            Still("StudyOpen",new Vector3(5.13f,1.64f,8.36f),new Vector3(6.6f,1.21f,8.36f));
            Still("Study",new Vector3(6.92f,1.61f,8.37f),new Vector3(9.76f,1.23f,8.58f));
            Still("Receiver",new Vector3(8.48f,1.61f,9.01f),new Vector3(9.02f,1.35f,10));
            var rx=Object.FindFirstObjectByType<AnalogRadio>();
            var seat=rx.Seat(camera);
            try
            {
                Still("RX47Off",seat,seat+Vector3.forward);
                rx.Preview(true,94.5f,.82f);
                Still("RX47On",seat,seat+Vector3.forward);
                rx.Preview(true,FmBand.High,.23f);
                Still("RX47End",seat,seat+Vector3.forward);
            }
            finally { rx.Preview(false,AnalogRadio.StartMHz,AnalogRadio.StartVolume); }
            Still("OfficeDesk",new Vector3(9.04f,1.61f,7.77f),new Vector3(9.78f,.91f,8.58f));
            Still("Stacks",new Vector3(8.21f,1.61f,8.43f),new Vector3(8.78f,1.26f,6.56f));
            StudyReview.Close(door);
            Still("Return",new Vector3(8.03f,1.61f,8.36f),new Vector3(6.61f,1.22f,8.36f));
            // Same projection as the preceding release, for paired measurements.
            camera.fieldOfView = 68f;
            Still("Entry68",new Vector3(0,1.64f,1),new Vector3(0,1.64f,6));
            camera.fieldOfView = fov;
            Still("Sconce",new Vector3(-.11f,1.66f,2.15f),new Vector3(-.81f,2.075f,2.7f));
            Still("Clock",new Vector3(4.48f,1.64f,8.17f),new Vector3(4.21f,1.72f,7.48f));
            Still("Radio",new Vector3(.15f,1.64f,5.35f),new Vector3(-.88f,1.19f,5.98f));
            Still("Window",new Vector3(.24f,1.64f,6.65f),new Vector3(-.25f,1.45f,9.32f));
            Still("Door",new Vector3(-.27f,1.64f,8.34f),new Vector3(5.6f,1.48f,8.36f));
            Still("Reverse",new Vector3(-.05f,1.64f,6.98f),new Vector3(0,1.48f,1));
            var eye0=new Vector3(0,1.64f,1);
            var aim=new Vector3(0,1.64f,6);
            string[] views={ "DirectDiffuse", "IndirectDiffuse", "DirectSpecular", "IndirectSpecular",
                             "Visibility", "Density", "Emission" };
            for (int j=0;j<views.Length;j++)
            {
                // Keep the reflection capture in the normal lit state.
                Shader.SetGlobalFloat("_RelayDebug",0);
                camera.transform.SetPositionAndRotation(eye0,Quaternion.identity);
                optics.UpdateReflection(camera);
                Shader.SetGlobalFloat("_RelayDebug",j+1);
                Still(views[j],eye0,aim);
            }
            Shader.SetGlobalFloat("_RelayDebug",0);
            ReportMemory(circuit);
            Measure(camera,data,eye0,aim,"nominal");
            data.renderPostProcessing=post;
            camera.targetTexture=target;
            circuit.SetLevel(RelayCircuit.Lamp.Entry,0);
            Still("EntryOff",eye0,aim);
            for (int k=0;k<5;k++) circuit.SetLevel((RelayCircuit.Lamp)k,0);
            circuit.roomPower=0;
            circuit.Apply(); // Invalidate the floor reflection before the isolated captures.
            Still("WindowOnly",eye0,aim);
            circuit.SetLevel(RelayCircuit.Lamp.Night,0);
            Still("AllOff",eye0,aim);
            Measure(camera,data,eye0,aim,"off");
        }
        finally
        {
            Shader.SetGlobalFloat("_RelayDebug",0);
            circuit.roomPower=savedRoomPower;
            for (int k=0;k<6;k++) circuit.SetLevel((RelayCircuit.Lamp)k,saved[k]);
            circuit.Apply();
            data.renderPostProcessing=post;
            color.postExposure.value = exposure;
            camera.transform.SetPositionAndRotation(pos,rot);
            camera.fieldOfView = fov;
            camera.targetTexture = original;
            data.antialiasing = aa;
            data.antialiasingQuality = quality;
            RenderTexture.active = previous;
            optics.Release();
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pixels);
        }
    }

    // A single snapshot of Unity's editor-side memory accounting. The driver
    // and format overrides on a phone can report different sizes.
    static void ReportMemory(RelayCircuit circuit)
    {
        long bytes=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(circuit.reflections);
        int count=1;
        foreach (var tex in Resources.FindObjectsOfTypeAll<Texture2D>())
        {
            string path=AssetDatabase.GetAssetPath(tex);
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/Art/Lighting/",StringComparison.Ordinal)) continue;
            bytes+=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
            count++;
        }
        long allocated=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
        Debug.Log($"Relay profiler backend={SystemInfo.graphicsDeviceName} lightingObjects={count} bytes={bytes} editorAllocation={allocated}");
    }

    // Editor-only HDR readback. No readback or per-frame allocations in the player.
    static void Measure(Camera camera, UniversalAdditionalCameraData data, Vector3 eye, Vector3 aim, string mode)
    {
        if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)) return;
        var old=camera.targetTexture;
        var active=RenderTexture.active;
        var hdr=RenderTexture.GetTemporary(1536,710,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        var buffer=new Texture2D(hdr.width,hdr.height,TextureFormat.RGBAFloat,false,true);
        try
        {
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
            Shader.SetGlobalFloat("_RelayLinearCapture",1);
            data.renderPostProcessing=false;
            camera.targetTexture=hdr;
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=hdr});
            RenderTexture.active=hdr;
            buffer.ReadPixels(new Rect(0,0,hdr.width,hdr.height),0,0);
            var colors=buffer.GetPixels();
            float[] y=new float[colors.Length];
            for (int i=0;i<colors.Length;i++)
            {
                var c=colors[i];
                y[i]=.2126f*c.r+.7152f*c.g+.0722f*c.b;
                if (float.IsNaN(y[i]) || float.IsInfinity(y[i])) throw new InvalidDataException("Invalid HDR");
            }
            Array.Sort(y);
            Debug.Log($"Relay HDR {mode} linear p01={y[y.Length/100]:F5} p50={y[y.Length/2]:F5} p99={y[y.Length*99/100]:F5} max={y[y.Length-1]:F5}");
            if (mode=="off" && y[y.Length-1]>.0005f) throw new InvalidDataException("Unexpected residual radiance");
        }
        finally
        {
            Shader.SetGlobalFloat("_RelayLinearCapture",0);
            camera.targetTexture=old;
            RenderTexture.active=active;
            RenderTexture.ReleaseTemporary(hdr);
            Object.DestroyImmediate(buffer);
        }
    }
}
