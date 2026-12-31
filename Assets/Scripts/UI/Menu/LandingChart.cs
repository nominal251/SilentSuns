using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SilentSuns.Menu
{
    // Sample the destination once. The scope covers the same landing site throughout the descent.
    internal sealed class LandingChart : System.IDisposable
    {
        private const int Samples = 512;
        private const float Span = 384;

        public Material Display { get; private set; }
        public Texture2D Heights { get; private set; }


        public static LandingChart Create(Scene surface, Vector3 site, MeshRenderer[] sections)
        {
            var shader = Resources.Load<Shader>("LanderContour");
            if (!shader || !shader.isSupported) return null;
            var chart = new LandingChart { Display = new Material(shader) };
            chart.Display.SetFloat("_Span",Span);
            chart.PlotFootprint(sections);
            // Mesh-only sites can still fly the course without invented contour data.
            if (!SystemInfo.SupportsTextureFormat(TextureFormat.RFloat)) return chart;
            foreach (var tile in Terrain.activeTerrains)
            {
                if (tile.gameObject.scene != surface) continue;
                var data = tile.terrainData;
                var local = site - tile.transform.position;
                if (local.x < 0 || local.z < 0 || local.x > data.size.x || local.z > data.size.z) continue;
                chart.Sample(data,local);
                break;
            }
            return chart;
        }

        Texture2D profiles;
        RenderTexture footprint;
        Material outline;

        // The touchdown site is the parked cabin centre. Project the actual sections
        // from above using the master computer's hull renderer at the map's scale.
        void PlotFootprint(MeshRenderer[] sections)
        {
            const float radius=32;
            Display.SetFloat("_SiteRadius",radius);
            var assets=TerminalUIAssets.Current;
            if (!assets || !assets.hullShader || sections==null) return;
            Bounds bounds=default;
            bool first=true;
            foreach(var section in sections)
            {
                if (!section) continue;
                if(first) bounds=section.bounds; else bounds.Encapsulate(section.bounds);
                first=false;
            }
            if(first)return;
            var basis=Matrix4x4.identity;
            basis.SetRow(1,SystemInfo.graphicsUVStartsAtTop ? Vector3.back : Vector3.forward);
            basis.SetRow(2,Vector3.up);
            var top=basis*Matrix4x4.Translate(-bounds.center);
            outline=new Material(assets.hullShader);
            outline.SetVector("_ProjectionScale",new Vector4(1/radius,1/radius,.45f/Mathf.Max(1,bounds.extents.y),0));
            footprint=new RenderTexture(384,384,0,RenderTextureFormat.ARGB32);
            footprint.Create();
            var surface=RenderTexture.GetTemporary(384,384,24,RenderTextureFormat.ARGB32);
            using var draw=new CommandBuffer {name="Touchdown footprint"};
            draw.SetRenderTarget(surface);
            draw.ClearRenderTarget(true,true,Color.clear);
            for(int i=0;i<sections.Length;i++)
            {
                var section=sections[i];
                if (!section || !section.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh)continue;
                var data=new MaterialPropertyBlock();
                data.SetFloat("_Region",(i+1)/8f);
                for(int j=0;j<filter.sharedMesh.subMeshCount;j++)
                    draw.DrawMesh(filter.sharedMesh,top*section.localToWorldMatrix,outline,j,0,data);
            }
            draw.Blit(surface,footprint,outline,1);
            Graphics.ExecuteCommandBuffer(draw);
            RenderTexture.ReleaseTemporary(surface);
            Display.SetTexture("_Footprint",footprint);
            Display.SetFloat("_HasFootprint",1);
        }

        private void Sample(TerrainData terrain, Vector3 local)
        {
            var size = terrain.size;
            float step = Span / Samples;
            float edge = (Span-step)*.5f;
            var points = terrain.GetInterpolatedHeights((local.x-edge)/size.x, (local.z-edge)/size.z,
                Samples,Samples,step/size.x,step/size.z);
            var values = new float[Samples*Samples];
            System.Buffer.BlockCopy(points,0,values,0,values.Length*sizeof(float));
            Heights = new Texture2D(Samples,Samples,TextureFormat.RFloat,false,true)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Heights.SetPixelData(values,0);
            Heights.Apply(false,true);
            Display.SetFloat("_Datum",points[Samples/2,Samples/2]);
        }

        // XY is the projected opening centre, Z is inverse magnification. Keep two
        // deeper cuts in view, offset towards their actual direction of travel.
        readonly Vector4[] projection=new Vector4[LandingCourse.Levels+1];
        void Project(LandingCourse course)
        {
            Vector2 previous=Vector2.zero;
            float previousScale=1;
            for(int i=0;i<=LandingCourse.Levels;i++)
            {
                bool pad=i==LandingCourse.Levels;
                Vector2 target=pad ? Vector2.zero : (Vector2)course.Openings[i];
                float z=i+(pad ? 0 : LandingCourse.Crossing)-course.Distance;
                float far=Mathf.Max(0,z);
                float inverse=1+.92f*far+.28f*far*far;
                if(z<0 && !pad) inverse=Mathf.Max(.025f,1+4.45f*z);
                float scale=1/inverse;
                Vector2 centre=z<0 ? Vector2.LerpUnclamped(course.Ship,target,scale) : target*scale;
                if(i>0)
                {
                    float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,1.04f,z));
                    var nested=previous+(target-previous).normalized*(previousScale*.066f);
                    centre=Vector2.Lerp(centre,nested,blend);
                }
                projection[i]=new Vector4(centre.x,centre.y,inverse,z);
                // Do not drag the next opening out of view when the current shelf
                // flies past. The first shelf has two possible lines of approach.
                previous=z<0 ? target : centre;
                previousScale=Mathf.Min(1,scale);
                if(i==0)
                {
                    float choice=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.012f,-.095f,Vector2.Dot(course.Ship,target)));
                    previous-=2*choice*previousScale*target;
                }
            }
            Display.SetVectorArray("_Planes",projection);
        }

        public void Track(LandingCourse course, Vector3 offset)
        {
            var p = course.Ship;
            var v = course.Velocity;
            if(!profiles)
            {
                profiles=new Texture2D(LandingCourse.Samples,LandingCourse.Levels+1,TextureFormat.RGBA32,false,true)
                    {wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Bilinear};
                profiles.SetPixels32(course.Profile);
                profiles.Apply(false,true);
                Display.SetTexture("_Profiles",profiles);
            }
            Project(course);
            var nose=course.Heading;
            Display.SetVector("_Nose",new Vector4(nose.x,nose.y,0,0));
            Display.SetVector("_Plot",new Vector4(p.x,p.y,v.x,v.y));
            Display.SetVector("_Flight",new Vector4(offset.x,offset.z,offset.y,course.Phase));
            Display.SetVector("_Gate",new Vector4(course.Distance,course.Final ? 1 : 0,
                course.Hold, (course.Final ? course.LinedUp : !course.Threat) ? 1 : 0));
            Display.SetVector("_Axis",new Vector4(course.Impact.x,course.Impact.y,LandingCourse.ShipRadius,GamePreferences.ReducedMotion?0:1));
            Display.SetFloat("_PadRadius",LandingCourse.PadRadius);
            Display.SetFloat("_Crossing",LandingCourse.Crossing);
            Display.SetVectorArray("_Openings",course.Openings);
            Display.SetVectorArray("_Axes",course.Axes);
            float sign = course.Last == LandingCourse.Result.Clear ? 1 : -1;
            Display.SetFloat("_Flash",course.Flash*sign);
        }

        public void Dispose()
        {
            if(profiles) Object.Destroy(profiles);
            if(footprint){footprint.Release(); Object.Destroy(footprint);}
            if(outline) Object.Destroy(outline);
            if (Display) Object.Destroy(Display);
            if (Heights) Object.Destroy(Heights);
        }
    }
}
