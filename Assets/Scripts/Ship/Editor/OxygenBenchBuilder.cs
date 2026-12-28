using UnityEngine;
using UnityEditor;
using System.Linq;

public static class OxygenBenchBuilder
{
    [MenuItem("Tools/Silent Suns/Rebuild suit oxygen rack")]
    public static void Build()
    {
        const string folder = "Assets/Art/SuitAir/";
        var root = new GameObject("Suit oxygen rack");
        try
        {
            var gauge = root.AddComponent<SuitAirGauge>();
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(folder + "OxygenBell.fbx"),root.transform);
            model.transform.localRotation = Quaternion.Euler(0,180,0);
            Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Radiator/" + name + ".mat");
            Material Finish(string name, Color32 tint, bool glass = false)
            {
                var path = folder + name + ".mat";
                var finish = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!finish)
                {
                    if (glass)
                        finish = new Material(AssetDatabase.LoadAssetAtPath<Shader>(folder + "BellGlass.shader"));
                    else
                    {
                        finish = new Material(Mat("Aged putty enamel"));
                        finish.color = tint;
                        finish.SetFloat("_Cull", 0);
                    }
                    AssetDatabase.CreateAsset(finish,path);
                }
                return finish;
            }
            var parts = model.GetComponentsInChildren<Transform>(true);
            gauge.spindle = parts.First(t => t.name == "Suit gauge - spindle");
            gauge.pilot = parts.First(t => t.name == "Service lamp").GetComponent<Renderer>();
            gauge.filling = Mat("Warning indicator");
            gauge.ready = Mat("Power LED");
            foreach(var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                string key = r.sharedMaterial.name;
                var material = key switch
                {
                    "Bottle enamel" => Finish(key,new Color32(54,100,103,255)),
                    "Ferric stain" => Finish(key,new Color32(116,72,47,255)),
                    "Windblown sand" => Finish(key,new Color32(170,146,112,255)),
                    "Scoured glass" => Finish(key,new Color32(156,169,169,255)),
                    "Bell glass" => Finish(key,default,true),
                    _ => Mat(key)
                };
                if (key == "Bell glass") r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (!material) throw new System.Exception("Missing cylinder finish " + key);
                r.sharedMaterial = material;
            }
            gauge.door = parts.First(t => t.name == "Entry lens").GetComponent<Renderer>();
            gauge.port = parts.First(t=>t.name == "Port shutter");
            gauge.starboard = parts.First(t=>t.name == "Starboard shutter");
            gauge.off = Mat("Rubber");
            gauge.segments = Enumerable.Range(0,30).Select(i => parts.First(t => t.name ==
                (i < 28 ? $"Emitter {i/7} {i%7}" : $"Separator {i-28}")).GetComponent<Renderer>()).ToArray();
            AudioClip Sound(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/SuitAir/" + name + ".wav");
            var fx = Resources.Load<UnityEngine.Audio.AudioMixer>("SilentSunsAudio").FindMatchingGroups("FX").First();
            AudioSource Speaker(string label, Vector3 at)
            {
                var speaker = new GameObject(label);
                speaker.transform.SetParent(root.transform, false);
                speaker.transform.localPosition = at;
                var source = speaker.AddComponent<AudioSource>();
                source.outputAudioMixerGroup = fx;
                source.playOnAwake = false;
                source.spatialBlend = .78f;
                source.minDistance = 1.6f;
                source.maxDistance = 7;
                source.dopplerLevel = 0;
                return source;
            }
            gauge.airflow = Speaker("Regulator",new Vector3(0,1.38f,.8f));
            gauge.airflow.loop = true;
            gauge.airflow.volume = 0;
            gauge.airflow.clip = Sound("Regulator");
            gauge.track = Speaker("Door drive",new Vector3(0,2.23f,-1.2f));
            gauge.closeSound = Sound("Sash");
            gauge.openSound = Sound("Release");
            gauge.seat = Sound("Seat");
            if (!gauge.airflow.clip || !gauge.closeSound || !gauge.openSound || !gauge.seat)
                throw new System.Exception("Missing bell audio");
            Debug.Log($"CHECK pivots {gauge.port.localEulerAngles} {gauge.starboard.localEulerAngles}");
            void Solid(string name, Vector3 center, Vector3 size, float yaw = 0)
            {
                var piece = new GameObject(name);
                piece.transform.SetParent(root.transform,false);
                piece.transform.localPosition = center;
                piece.transform.localRotation = Quaternion.Euler(0,yaw,0);
                piece.AddComponent<BoxCollider>().size = size;
            }
            Solid("Tank rack",new Vector3(.021f,.76f,.997f),new Vector3(.94f,1.51f,.62f));
            Solid("Floor",new Vector3(0,-.121f,0),new Vector3(2.48f,.26f,2.47f));
            Solid("Threshold",new Vector3(0,-.128f,-1.313f),new Vector3(1.97f,.26f,.422f));
            Solid("Lintel",new Vector3(0,2.394f,-1.283f),new Vector3(2.11f,.23f,.521f));
            Solid("Ceiling",new Vector3(0,2.71f,0),new Vector3(2.69f,.35f,2.69f));
            for(int i=0; i<18; i++)
            {
                float a = 43 + (i+.5f)*(274f/18f);
                Solid("Shell",Quaternion.Euler(0,a,0)*new Vector3(0,1.25f,-1.485f),new Vector3(.423f,2.55f,.154f),a);
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root,"Assets/Prefabs/Ship/SuitAir.prefab");
            AssetDatabase.SaveAssets();
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab.transform,out string guid,out long id);
            // The complete prefab can be moved to other landing sites as one object.
            var portable = new GameObject("Oxygen refill station");
            try
            {
                var zone = portable.AddComponent<BoxCollider>();
                zone.center = new Vector3(0,1.04f,-.09f);
                zone.size = new Vector3(1.64f,1.84f,1.24f);
                zone.isTrigger = true;
                portable.AddComponent<ResetOxygen>();
                PrefabUtility.InstantiatePrefab(prefab,portable.transform);
                PrefabUtility.SaveAsPrefabAsset(portable,"Assets/Prefabs/Ship/OxygenBell.prefab");
            }
            finally { Object.DestroyImmediate(portable); }
            Debug.Log($"CHECK AIR {guid} {id}");
        }
        finally { Object.DestroyImmediate(root); }
    }

    public static void RebuildBoth()
    {
        CoreDockBuilder.Build();
        Build();
    }
}

