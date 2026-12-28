using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEditor;

public static class RadiatorPrefab
{
    const string Folder = "Assets/Art/Radiator/";
    const string Output = "Assets/Prefabs/Ship/R04.prefab";

    [MenuItem("Tools/Silent Suns/Rebuild radiator panel")]
    public static void Build()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "R04.fbx");
        var root = new GameObject("R04 - Radiator service");
        try
        {
            var r = root.AddComponent<RadiatorStation>();
            root.tag = "Interactable";
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0,0,-.045f);
            box.size = new Vector3(.8f,.62f,.18f);
            var model = Object.Instantiate(prefab,root.transform);
            model.name = "Radiator front";
            model.transform.localRotation = Quaternion.Euler(0,180,0);
            var parts = model.GetComponentsInChildren<Transform>();
            Transform Get(string key) => parts.First(t=>t.name==key);
            r.inlet=Get("Inlet - quarter turn about Z");
            r.outlet=Get("Outlet - quarter turn about Z");
            r.leftClamp=Get("Left - swing clamp");r.rightClamp=Get("Right - swing clamp");
            r.leftBolt=Get("Left - tension bolt");r.rightBolt=Get("Right - tension bolt");
            r.cap=Get("R04 - Lift out filter cap");r.damaged=Get("R04 - Split return seal");
            r.spare=Get("R04 - Spare gasket");r.bleed=Get("Bleed - spring return");
            r.indicator=Get("Alarm lamp").GetComponent<Renderer>();
            r.readyLamp=Get("Supply lamp").GetComponent<Renderer>();
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            {
                string id=renderer.sharedMaterial.name;
                if (renderer.bounds.center.y>.091f && Mathf.Abs(renderer.bounds.center.x)<.283f &&
                    renderer.bounds.center.z<-.086f && renderer.name!="CRT phosphor")
                {
                    Object.DestroyImmediate(renderer.gameObject);
                    continue;
                }
                string hex=id switch {
                    "Graphite powder coat"=>"525961","Burnished steel"=>"acb2b9","Aged putty enamel"=>"aaa89e",
                    "Rubber"=>"14181d","Well"=>"080910","Worn brass"=>"ba8a4c","Cast iron"=>"505865",
                    "Service print"=>"fff3cd","Oxide red paint"=>"b52b19","Brittle seal"=>"9b4027",
                    "Viton seal"=>"ff913c","Safety yellow"=>"e7a43a","Phosphor glass"=>"040729",
                    "Power LED"=>"75ff96","Warning indicator"=>"ff680d",_=>"535860"};
                string path=Folder+id+".mat";
                var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!mat)
                {
                    mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(mat,path);
                }
                ColorUtility.TryParseHtmlString("#"+hex,out var color);
                mat.color=color;
                mat.SetFloat("_Smoothness",.33f);
                mat.SetFloat("_Metallic",id=="Burnished steel"||id=="Worn brass"?.41f:.04f);
                if (id=="Warning indicator" || id=="Power LED")
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",color.linear*(id=="Power LED"?1.6f:id=="Service print"?.43f:.052f));
                EditorUtility.SetDirty(mat);
                renderer.sharedMaterial=mat;
            }
            r.coolant=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Coolant.mat");
            AudioClip Clip(string a)=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/"+a);
            r.hiss=Clip("ShipControls/ValveBleed.wav");r.sealSpit=Clip("ShipControls/SealSpit.wav");r.clack=Clip("Lander/DockingClamp.wav");
            r.click=Clip("ShipControls/PanelPress.wav");r.latch=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/Trial/snap.wav");
            r.passed=Clip("Scanners/ContactLock.wav");
            var asset=PrefabUtility.SaveAsPrefabAsset(root,Output);
            AssetDatabase.SaveAssets();
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset.transform,out string guid,out long transformId);
            Debug.Log("R04 BUILT "+guid+" "+transformId);
        }
        finally { Object.DestroyImmediate(root); }
    }
}

