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
        string path = Path.GetFullPath("build/Review");
        try
        {
            Directory.CreateDirectory(path);
            if (!RenderPipeline.SupportsRenderRequest(camera,request))
            {
                Debug.LogWarning("Cannot render a review with this editor backend");
                return;
            }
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
        }
        finally
        {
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
}
