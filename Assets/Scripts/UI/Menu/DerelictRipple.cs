using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SilentSuns.Menu
{
    public sealed class DerelictRipple : MonoBehaviour
    {
        private Camera camera;
        private UniversalAdditionalCameraData data;
        private CameraOverrideOption oldColor, oldDepth;
        private Material material;
        private GameObject surface;
        private Vector3 origin;
        private Vector4[] audioHistory;
        private bool hasAudioPressure;
        public void SetAudioHistory(Vector4[] history)
        {
            audioHistory=history;
            hasAudioPressure=false;
            foreach(var sample in history) if(sample.x>.005f) { hasAudioPressure=true; break; }
            material.SetVectorArray("_RoarHistory",history);
            material.SetFloat("_Motion",GamePreferences.ReducedMotion ? 0 : 1);
        }
        private Vector4 PressureAt(float delay)
        {
            if(audioHistory==null) return Vector4.zero;
            float sample=Mathf.Clamp(delay*30,0,audioHistory.Length-1);
            int index=Mathf.FloorToInt(sample);
            return Vector4.Lerp(audioHistory[index],audioHistory[Mathf.Min(index+1,audioHistory.Length-1)],sample-index);
        }
        private Vector3 course;
        private float launchTime, clearance;
        public const float WaveSpeed=.55f;
        public const float WaveDuration=2.7f;
        // Keep an off-screen pressure source at the edge of the picture. Projecting
        // through z=0 used to put it infinitely far away, then turn it off.
        private Vector2 WaveOrigin()
        {
            Vector3 local = camera.transform.InverseTransformPoint(origin);
            float height = 2f * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f);
            float depth = Mathf.Max(camera.nearClipPlane, Mathf.Abs(local.z));
            var p = new Vector2(local.x / camera.aspect, local.y) / (height * depth);
            return Vector2.one * .5f + Vector2.ClampMagnitude(p, .51f);
        }
        public void BeginDeparture(Vector3 direction, float duration, float standOff)
        {
            course=direction;
            launchTime=duration;
            clearance=standOff;
        }

        private float TransitDelay(Vector3 point)
        {
            float distance=Mathf.Max(0,Vector3.Dot(point-origin,course));
            return launchTime*(1+distance/Mathf.Max(2*clearance,.001f));
        }

        public float ScreenResponse(Bounds bounds,float age,float previousAge,float departureAge,float audible)
        {
            var center=WaveOrigin();
            // The window's projected wave only describes the front cabin. Continue
            // the same pulse down the hull to instruments outside the camera cone.
            float metres = Vector3.Distance(origin, bounds.center);
            Vector3 face = camera.WorldToViewportPoint(bounds.center);
            if (metres > 12f || face.z <= camera.nearClipPlane || camera.transform.InverseTransformPoint(origin).z <= 0 ||
                face.x < -.2f || face.x > 1.2f || face.y < -.2f || face.y > 1.2f)
            {
                float delay = Mathf.Min(2.85f, metres / 14f);
                return WaveResponse(delay * WaveSpeed, TransitDelay(bounds.center),
                    age, previousAge, departureAge, audible);
            }
            Vector2 nearest=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            float minX=float.PositiveInfinity,minY=minX,maxX=float.NegativeInfinity,maxY=maxX;
            for(int i=0;i<8;i++)
            {
                Vector3 corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                Vector3 v=camera.WorldToViewportPoint(corner);
                Vector2 p=new Vector2((v.x-center.x)*camera.aspect,v.y-center.y);
                minX=Mathf.Min(minX,p.x);maxX=Mathf.Max(maxX,p.x);
                minY=Mathf.Min(minY,p.y);maxY=Mathf.Max(maxY,p.y);
            }
            nearest=new Vector2(Mathf.Clamp(0,minX,maxX),Mathf.Clamp(0,minY,maxY));
            return WaveResponse(nearest.magnitude, TransitDelay(bounds.center), age, previousAge, departureAge, audible);
        }

        public float VisorResponse(Vector2 viewport, float age, float previousAge, float departureAge, float audible)
        {
            var center = WaveOrigin();
            Vector2 offset = new Vector2((viewport.x - center.x) * camera.aspect, viewport.y - center.y);
            return WaveResponse(offset.magnitude, TransitDelay(camera.transform.position), age, previousAge, departureAge, audible);
        }

        private float WaveResponse(float distance, float transitDelay, float age, float previousAge, float departureAge, float audible)
        {
            float delay=distance/WaveSpeed;
            float normal=Mathf.Max(Response(age-delay),Response(previousAge-delay))*audible;
            Vector4 pressure=PressureAt(delay);
            normal=Mathf.Max(normal,Mathf.Clamp01(pressure.x*.45f+Mathf.Abs(pressure.y)*1f));
            float departure=departureAge<0?0:Response(departureAge-transitDelay);
            return Mathf.Max(normal,departure);
        }
        private static float Response(float local)
        {
            if(local<-.035f) return 0;
            return Mathf.Exp(-Mathf.Pow((local-.12f)/.24f,2));
        }
        public void Configure(Camera view, Vector3 window, Material template)
        {
            camera=view; origin=window;
            data=view.GetUniversalAdditionalCameraData();
            oldColor=data.requiresColorOption;
            oldDepth=data.requiresDepthOption;
            data.requiresDepthTexture=true;
            data.requiresColorTexture=true;
            material=new Material(template);
            surface=GameObject.CreatePrimitive(PrimitiveType.Quad);
            surface.name="Resonance refraction";
            Destroy(surface.GetComponent<Collider>());
            surface.transform.SetParent(view.transform,false);
            var renderer=surface.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material; renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            Tick(10,10,0,-1);
        }
        private float transit, fire;
        private Renderer hull;
        public void SetHull(Renderer renderer) => hull = renderer;

        public void SetFire(float amount, float surge, float clock)
        {
            fire = hull && hull.enabled && hull.gameObject.activeInHierarchy ? amount : 0;
            // Skip foreground pixels before sampling the distant silhouette.
            float nearest = 0;
            if (fire > .002f)
            {
                var box = hull.bounds;
                var axis = camera.transform.forward;
                var extent = new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z));
                nearest = Vector3.Dot(axis, box.center - camera.transform.position) - Vector3.Dot(extent, box.extents);
            }
            material.SetVector("_Fire", new Vector4(fire, surge, nearest, clock));
        }
        public void SetTransit(float inside, Vector4 band, float age, float passTime, bool apparition)
        {
            material.SetVector("_Band",band);
            material.SetVector("_Course",course);
            transit=age<0 ? Mathf.SmoothStep(0,1,inside/.4f) : 1-Mathf.SmoothStep(0,1,(age-passTime)/.7f);
            material.SetFloat("_Transit",transit);
            material.SetFloat("_Crossing",age);
            material.SetFloat("_Apparition",apparition ? 1 : 0);
            material.SetFloat("_Calm",GamePreferences.SteadyLights ? 1 : 0);
        }
        public void Tick(float age,float previousAge,float strength,float departureAge)
        {
            float z=camera.nearClipPlane+.02f;
            float height=2*z*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
            surface.transform.localPosition=new Vector3(0,0,z);
            surface.transform.localScale=new Vector3(height*camera.aspect*1.01f,height*1.01f,1);
            var center=WaveOrigin();
            material.SetVector("_Origin",new Vector4(center.x,center.y,0,0));
            material.SetFloat("_Age",age);
            material.SetFloat("_PreviousAge",previousAge);
            material.SetFloat("_Speed",WaveSpeed);
            material.SetFloat("_Duration",WaveDuration);
            material.SetFloat("_DepartureAge",departureAge);
            material.SetFloat("_Strength",GamePreferences.ReducedMotion?0:strength);
            surface.SetActive(fire>.002f || transit>.001f || !GamePreferences.ReducedMotion &&
                (hasAudioPressure || ((age<WaveDuration || previousAge<WaveDuration) && strength>.001f)));
        }
        private void OnDestroy()
        {
            if(data!=null)
            {
                data.requiresDepthOption=oldDepth;
                data.requiresColorOption=oldColor;
            }
            if(surface!=null) Destroy(surface);
            if(material!=null) Destroy(material);
        }
    }
}
