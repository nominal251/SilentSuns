using UnityEngine;
using UnityEngine.InputSystem;

// Scene-local harness. No global hotkeys or campaign state.
public sealed class FieldHardwarePreview : MonoBehaviour
{
    public Camera lens;
    public FieldMechanism[] assemblies;
    public FieldMechanism Current { get; private set; }
    public bool manual;

    void Start() => Select(0);
    public void Select(int index)
    {
        Current=assemblies[index];
        foreach(var a in assemblies) a.gameObject.SetActive(a==Current);
        Current.ResetMachine();
        SetView(index,0);
        Physics.SyncTransforms();
    }
    public void SetView(int index,float orbit)
    {
        float range=index==1?1.98f:1.93f;
        Vector3 focus=new Vector3(0,index==0?.382f:.414f,-.02f);
        lens.transform.position=focus+Quaternion.Euler(9,orbit+(index==1?-5:10),0)*Vector3.back*range;
        lens.transform.LookAt(focus);
    }
    public bool TryControl(Ray ray, int direction)
    {
        if(!Physics.Raycast(ray,out var hit,6))return false;
        if(hit.collider.GetComponentInParent<FieldMechanism>()!=Current)return false;
        return Current.Operate(hit.collider.name,direction);
    }
    void Update()
    {
        if(manual || !Current)return;
        var k=Keyboard.current;
        if(k!=null)
        {
            if(k.f6Key.wasPressedThisFrame) Select(0);
            if(k.f7Key.wasPressedThisFrame) Select(1);
            if(k.f8Key.wasPressedThisFrame) Select(2);
            if(k.rKey.wasPressedThisFrame) Current.ResetMachine();
        }
        var mouse=Mouse.current;
        if(mouse!=null)
        {
            bool down=mouse.leftButton.wasPressedThisFrame;
            if(down || mouse.rightButton.wasPressedThisFrame)
                TryControl(lens.ScreenPointToRay(mouse.position.ReadValue()),down?1:-1);
        }
        Current.Tick(Time.deltaTime);
    }
}
