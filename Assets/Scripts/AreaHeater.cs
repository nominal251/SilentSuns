using System.Collections.Generic;
using UnityEngine;

public class AreaHeater : MonoBehaviour
{
    [SerializeField] private float tickInterval=5f;
    [SerializeField] private int stacksPerTick=2;
    private readonly HashSet<Collider> contacts=new();
    private BodyTemp suit;
    private float untilTick;

    private void OnTriggerStay(Collider other)
    {
        var target=other.GetComponentInParent<BodyTemp>();
        if(!target || (suit && suit!=target)) return;
        if(!suit)
        {
            suit=target;
            suit.EnterHeat();
            untilTick=Mathf.Max(.1f,tickInterval);
        }
        contacts.Add(other);
    }
    private void OnTriggerExit(Collider other)
    {
        if(contacts.Remove(other) && contacts.Count==0) Release();
    }
    private void Release()
    {
        if(suit) suit.ExitHeat();
        suit=null; contacts.Clear();
    }
    private void OnDisable() => Release();
    private void FixedUpdate()
    {
        if(!suit || SilentSuns.Menu.TerminalPause.BlocksGameplayInput) return;
        contacts.RemoveWhere(c=>!c || !c.enabled || !c.gameObject.activeInHierarchy);
        if(contacts.Count==0) { Release(); return; }
        untilTick-=Time.fixedDeltaTime;
        if(untilTick>0) return;
        untilTick+=Mathf.Max(.1f,tickInterval);
        suit.changeColdStacks(-stacksPerTick);
    }

    public void BuildHousing()
    {
        AddPlate("Radiator housing",new Vector3(0,.53f,0),new Vector3(.8f,1.06f,.48f),new Color32(44,55,61,255));
        for(int i=0;i<6;i++)
            AddPlate("Heat grille",new Vector3(0,.28f+i*.115f,-.25f),new Vector3(.62f,.052f,.035f),new Color32(239,153,81,255));
        var label=StationPlacard.Install(transform,1.22f);
        label.Show("SUIT HEATER");
    }
    private void AddPlate(string label,Vector3 position,Vector3 size,Color color)
    {
        var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name=label; part.transform.SetParent(transform,false);
        part.transform.localPosition=position; part.transform.localScale=size;
        if(label!="Radiator housing") Destroy(part.GetComponent<BoxCollider>());
        var block=new MaterialPropertyBlock();
        block.SetColor("_BaseColor",color); block.SetColor("_Color",color);
        part.GetComponent<Renderer>().SetPropertyBlock(block);
    }
}