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
        }
        private Vector4 PressureAt(float delay)
        {
            if(audioHistory==null) return Vector4.zero;
            float sample=Mathf.Clamp(delay*30,0,audioHistory.Length-1);
            int index=Mathf.FloorToInt(sample);
            return Vector4.Lerp(audioHistory[index],audioHistory[Mathf.Min(index+1,audioHistory.Length-1)],sample-index);
        }
        private Vector2 exitDirection=Vector2.right;
        public const float WaveSpeed=.55f;
        public const float WaveDuration=2.7f;
        public const float DepartureSpeed=.85f;
        private float departureStart=1;
        private float departureDuration=3.1f;
        public void BeginDeparture(Vector3 position,Vector3 direction)
        {
            Vector3 a=camera.WorldToViewportPoint(position);
            Vector3 b=camera.WorldToViewportPoint(position+direction.normalized*8);
            exitDirection=new Vector2((b.x-a.x)*camera.aspect,b.y-a.y).normalized;
            if(exitDirection.sqrMagnitude<.01f) exitDirection=Vector2.right;
            Vector3 center=camera.WorldToViewportPoint(origin);
            float first=float.NegativeInfinity,last=float.PositiveInfinity;
            for(int i=0;i<4;i++)
            {
                Vector2 corner=new Vector2(((i&1)-center.x)*camera.aspect,((i>>1)-center.y));
                float projection=Vector2.Dot(corner,exitDirection);
                first=Mathf.Max(first,projection); last=Mathf.Min(last,projection);
            }
            departureStart=first+.08f;
            departureDuration=(departureStart-last+.3f)/DepartureSpeed;
        }
        public float ScreenResponse(Bounds bounds,float age,float previousAge,float departureAge,float audible)
        {
            Vector3 center=camera.WorldToViewportPoint(origin);
            Vector2 nearest=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            float minX=float.PositiveInfinity,minY=minX,maxX=float.NegativeInfinity,maxY=maxX;
            float leading=float.NegativeInfinity;
            for(int i=0;i<8;i++)
            {
                Vector3 corner=bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                Vector3 v=camera.WorldToViewportPoint(corner);
                Vector2 p=new Vector2((v.x-center.x)*camera.aspect,v.y-center.y);
                minX=Mathf.Min(minX,p.x);maxX=Mathf.Max(maxX,p.x);
                minY=Mathf.Min(minY,p.y);maxY=Mathf.Max(maxY,p.y);
                leading=Mathf.Max(leading,Vector2.Dot(p,exitDirection));
            }
            nearest=new Vector2(Mathf.Clamp(0,minX,maxX),Mathf.Clamp(0,minY,maxY));
            return WaveResponse(nearest.magnitude, leading, age, previousAge, departureAge, audible);
        }

        public float VisorResponse(Vector2 viewport, float age, float previousAge, float departureAge, float audible)
        {
            Vector3 center = camera.WorldToViewportPoint(origin);
            if (center.z <= 0) return 0;
            Vector2 offset = new Vector2((viewport.x - center.x) * camera.aspect, viewport.y - center.y);
            return WaveResponse(offset.magnitude, Vector2.Dot(offset, exitDirection), age, previousAge, departureAge, audible);
        }

        private float WaveResponse(float distance, float leading, float age, float previousAge, float departureAge, float audible)
        {
            float delay=distance/WaveSpeed;
            float normal=Mathf.Max(Response(age-delay),Response(previousAge-delay))*audible;
            Vector4 pressure=PressureAt(delay);
            normal=Mathf.Max(normal,Mathf.Clamp01(pressure.x*.45f+Mathf.Abs(pressure.y)*1f));
            float departure=departureAge<0?0:Response(departureAge-(departureStart-leading)/DepartureSpeed);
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
            oldColor=data.requiresColorOption; oldDepth=data.requiresDepthOption;
            data.requiresColorTexture=true; data.requiresDepthTexture=true;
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
        public void Tick(float age,float previousAge,float strength,float departureAge)
        {
            float z=camera.nearClipPlane+.02f;
            float height=2*z*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f);
            surface.transform.localPosition=new Vector3(0,0,z);
            surface.transform.localScale=new Vector3(height*camera.aspect*1.01f,height*1.01f,1);
            Vector3 center=camera.WorldToViewportPoint(origin);
            material.SetVector("_Origin",new Vector4(center.x,center.y,0,0));
            material.SetFloat("_InteriorDepth",center.z+.25f);
            material.SetFloat("_Age",age);
            material.SetFloat("_PreviousAge",previousAge);
            material.SetFloat("_Speed",WaveSpeed);
            material.SetFloat("_Duration",WaveDuration);
            material.SetFloat("_DepartureAge",departureAge);
            material.SetFloat("_DepartureSpeed",DepartureSpeed);
            material.SetFloat("_DepartureStart",departureStart);
            material.SetFloat("_DepartureDuration",departureDuration);
            material.SetVector("_ExitDirection",new Vector4(exitDirection.x,exitDirection.y,0,0));
            material.SetFloat("_Strength",GamePreferences.ReducedMotion?0:strength);
            surface.SetActive(!GamePreferences.ReducedMotion && center.z>0 &&
                (hasAudioPressure || ((age<WaveDuration || previousAge<WaveDuration) && strength>.001f) || (departureAge>=0 && departureAge<departureDuration)));
        }
        private void OnDestroy()
        {
            if(data!=null) { data.requiresColorOption=oldColor; data.requiresDepthOption=oldDepth; }
            if(surface!=null) Destroy(surface);
            if(material!=null) Destroy(material);
        }
    }
}
