using UnityEngine;
using UnityEngine.Rendering;

// Drops are simulated in the ship's frame. The pressure impulse only acts at separation.
internal sealed class CoolantLeak
{
    private struct Drop
    {
        public Transform mesh;
        public Vector3 velocity;
        public float age, lifetime, diameter;
    }

    private readonly Drop[] drops = new Drop[20];
    private readonly Transform panel;
    private readonly Material liquid;
    private readonly System.Random random = new System.Random();
    private readonly Vector3 crack = new Vector3(-.022f,-.122f,-.108f);
    private float buildup, size, wait, interval;
    private int next = 1;

    public CoolantLeak(Transform panel, Material liquid)
    {
        this.panel = panel;
        this.liquid = liquid;
    }

    private float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());

    private Transform GetDrop(int slot)
    {
        if (!drops[slot].mesh)
        {
            var bead = new GameObject("Coolant",typeof(MeshFilter),typeof(MeshRenderer));
            bead.transform.SetParent(panel,false);
            bead.GetComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            var renderer = bead.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = liquid;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            drops[slot].mesh = bead.transform;
        }
        drops[slot].mesh.gameObject.SetActive(true);
        return drops[slot].mesh;
    }

    private void Release(Vector3 origin,Vector3 velocity,float diameter)
    {
        int slot = next;
        next = next == drops.Length-1 ? 1 : next+1;
        var bead = GetDrop(slot);
        bead.localPosition = origin;
        bead.localRotation = Quaternion.LookRotation(velocity);
        bead.localScale = Vector3.one * diameter;
        drops[slot].age = 0;
        drops[slot].lifetime = Range(2.1f,3.45f);
        drops[slot].diameter = diameter;
        drops[slot].velocity = velocity;
    }

    public bool Tick(float dt,float pressure)
    {
        if(dt<=0 || !liquid) return false;
        for(int j=1;j<drops.Length;j++)
        {
            ref var d = ref drops[j];
            if(!d.mesh || !d.mesh.gameObject.activeSelf) continue;
            d.age += dt;
            if(d.age >= d.lifetime) { d.mesh.gameObject.SetActive(false); continue; }
            d.mesh.localPosition += d.velocity * dt;
            float wobble = .22f*Mathf.Cos(24*d.age)*Mathf.Exp(-4*d.age);
            float fade = Mathf.SmoothStep(0,1,(d.lifetime-d.age)/.42f);
            d.mesh.localScale = new Vector3(1-wobble*.5f,1-wobble*.5f,1+wobble)*(fade*d.diameter);
        }

        if(pressure <= .03f)
        {
            if(drops[0].mesh) drops[0].mesh.gameObject.SetActive(false);
            buildup = wait = 0;
            return false;
        }
        if((wait-=dt)>0) return false;
        if(buildup==0)
        {
            interval = Range(.23f,.52f);
            size = Range(.009f,.018f);
        }
        float fraction = Mathf.Clamp01(pressure/1.8f);
        buildup = Mathf.Min(1,buildup + dt*Mathf.Sqrt(fraction)/interval);
        float diameter = size*Mathf.Pow(buildup,.45f);
        var head = GetDrop(0);
        head.localPosition = crack + new Vector3(-.28f,-.16f,-.68f)*diameter;
        head.localScale = new Vector3(1,1,1+.35f*buildup)*diameter;
        if(buildup<1) return false;

        Vector3 axis = new Vector3(Range(-1,.45f),Range(-.82f,.48f),-1).normalized;
        Vector3 velocity = axis * Range(.074f,.145f) * Mathf.Sqrt(fraction);
        Release(head.localPosition,velocity,diameter);
        int flecks = random.Next(1,4);
        for(int j=0;j<flecks;j++)
        {
            var drift = new Vector3(Range(-.065f,.065f),Range(-.052f,.052f),-.015f);
            Release(head.localPosition,velocity*Range(.55f,1.2f)+drift*fraction,diameter*Range(.19f,.48f));
        }
        head.gameObject.SetActive(false);
        wait = random.Next(3)==0 ? Range(.35f,.85f) : Range(.04f,.18f);
        buildup = 0;
        return true;
    }
}
