using UnityEngine;
using UnityEditor;
using System.Linq;

public static class CoreDockBuilder
{
    [MenuItem("Tools/Silent Suns/Rebuild core return")]
    public static void Build()
    {
        var root = new GameObject("Core return bay");
        try
        {
            var station = root.AddComponent<CoreReturnStation>();
            var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/CoreDock/CoreDock.fbx"),root.transform);
            model.transform.localRotation = Quaternion.Euler(0,180,0);
            var parts = model.GetComponentsInChildren<Transform>(true);
            Transform Get(string key) => parts.First(t => t.name == key);
            Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Radiator/" + name + ".mat");
            station.dark = Mat("Rubber");
            station.amber = Mat("Warning indicator");
            station.green = Mat("Power LED");
            foreach(var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var material = Mat(r.sharedMaterial.name);
                if (!material) throw new System.Exception("No dock material for " + r.name);
                r.sharedMaterial = material;
            }
            station.receiver = Get("Core receiver - lift");
            station.leftJaw = Get("Left shoe slide");
            station.rightJaw = Get("Right shoe slide");
            station.beacon = Get("Beacon").GetComponent<Renderer>();
            station.lamps = Enumerable.Range(0,8).Select(i=>Get("Pilot "+i).GetComponent<Renderer>()).ToArray();
            station.legends = new[]{"STANDBY","BAY OPEN","CLAMPED","UNLOADING","CORE STORED"}.Select(s=>Get("Print "+s).gameObject).ToArray();
            for(int i=0;i<station.legends.Length;i++) station.legends[i].SetActive(i==0);
            station.socket = new GameObject("Drill seat").transform;
            station.socket.SetParent(root.transform,false);
            station.socket.localPosition = new Vector3(0,.156f,0);
            var deck = root.AddComponent<BoxCollider>();
            deck.center = new Vector3(0,.05f,0);
            deck.size = new Vector3(1.35f,.192f,1.35f);
            var cabinet = root.AddComponent<BoxCollider>();
            cabinet.center = new Vector3(-.955f,.694f,0);
            cabinet.size = new Vector3(.48f,1.46f,.48f);
            var grip = new GameObject("Return lever"){tag="Interactable"};
            grip.transform.SetParent(root.transform,false);
            grip.transform.localPosition = new Vector3(-.955f,1.005f,-.425f);
            grip.AddComponent<BoxCollider>().size = new Vector3(.43f,.362f,.31f);
            var handle = station.handle = grip.AddComponent<FlipSwitch2>();
            handle.onInteracted = new UnityEngine.Events.UnityEvent();
            handle.lever = Get("Transfer lever - X hinge");
            handle.offRotation = new Vector3(-22,0,0);
            handle.onRotation = new Vector3(36,0,0);
            handle.animationDuration = .32f;
            handle.audioSource = grip.AddComponent<AudioSource>();
            handle.audioSource.playOnAwake = false;
            handle.audioSource.spatialBlend = 1;
            handle.audioSource.minDistance = 1.5f;
            handle.audioSource.maxDistance = 9f;
            AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/"+path+".wav");
            station.clampSound = Clip("Lander/DockingClamp");
            station.storedSound = Clip("Scanners/ContactLock");
            handle.switchSound = Clip("ShipControls/PanelPress");
            if (!station.clampSound || !station.storedSound || !handle.switchSound) throw new System.Exception("Missing core return sound");
            Debug.Log($"DOCK left {station.leftJaw.position} local {station.leftJaw.localPosition} right {station.rightJaw.position} handle {handle.lever.position} grip {Get("Pull handle").position} base {handle.lever.localEulerAngles}");
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/Ship/CoreDock.prefab");
            AssetDatabase.SaveAssets();
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(prefab.transform,out string guid,out long id);
            Debug.Log($"DOCK PREFAB {guid} {id}");
        }
        finally { Object.DestroyImmediate(root); }
    }
}
