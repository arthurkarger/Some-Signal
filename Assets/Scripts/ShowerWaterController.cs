using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// A static pool of quads. All trajectories are evaluated on the GPU, even the
// small secondary droplets. No particle system allocations or physics bodies.
internal sealed class ShowerWaterController
{
    readonly Mesh pool;
    readonly MeshRenderer renderer;
    readonly Material material;
    readonly Plane[] planes=new Plane[6];
    readonly Camera view;
    readonly UniversalAdditionalCameraData data;
    readonly CameraOverrideOption originalDepth;
    bool needsDepth;
    internal int Count {get;}
    internal ShowerWaterController(Transform root,Camera camera,Material effect,int limit)
    {
        view=camera;
        data=camera.GetUniversalAdditionalCameraData();
        originalDepth=data.requiresDepthOption;
        Count=Mathf.Clamp(limit,128,1250);
        var obj=new GameObject("Steam and droplets");
        obj.transform.SetParent(root,false);
        obj.layer=BathroomReflectionController.MistLayer;
        var vertices=new Vector3[Count*4];
        var uv=new Vector2[vertices.Length];
        var indices=new int[Count*6];
        var rng=new System.Random(5367);
        for(int i=0;i<Count;i++)
        {
            var seed=new Vector3((float)rng.NextDouble(),(float)rng.NextDouble(),(i+.5f)/Count);
            int v=i*4,k=i*6;
            for(int j=0;j<4;j++)
            {
                vertices[v+j]=seed;
                uv[v+j]=new Vector2((j==1||j==2)?1:-1,j<2?-1:1);
            }
            indices[k]=indices[k+3]=v;indices[k+1]=v+1;indices[k+2]=indices[k+4]=v+2;indices[k+5]=v+3;
        }
        pool=new Mesh{name="Shower pool",vertices=vertices,uv=uv,triangles=indices};
        pool.bounds=new Bounds(new Vector3(2.61f,1.3f,4.7f),new Vector3(3,2.6f,2.6f));
        pool.UploadMeshData(true);
        obj.AddComponent<MeshFilter>().sharedMesh=pool;
        renderer=obj.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode=ShadowCastingMode.Off;
        renderer.receiveShadows=false;
        renderer.sharedMaterial=material=new Material(effect);
        renderer.enabled=false;
    }
    internal void Tick(float flow,float steam,bool nearby)
    {
        bool visible=nearby && (flow>.001f || steam>.005f);
        if(visible)
        {
            GeometryUtility.CalculateFrustumPlanes(view,planes);
            visible=GeometryUtility.TestPlanesAABB(planes,pool.bounds);
        }
        bool soft=visible && steam>.005f;
        if(soft!=needsDepth && data)
        {
            needsDepth=soft;
            data.requiresDepthOption=soft?CameraOverrideOption.On:originalDepth;
        }
        if(!renderer) return;
        renderer.enabled=visible;
        if(!visible) return;
        material.SetFloat("_Flow",flow);
        material.SetFloat("_Steam",steam);
    }
    internal void Dispose()
    {
        if(needsDepth && data) data.requiresDepthOption=originalDepth;
        Object.Destroy(pool);
        Object.Destroy(material);
    }
}
