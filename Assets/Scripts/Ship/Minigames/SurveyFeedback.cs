using UnityEngine;
using System.Collections;
using UnityEngine.UI;
using static SurveyInstrumentPanel;
internal static class SurveyFeedback {
 public static AudioSource Tone(Component b,string cue,float pitch=1,bool repeat=false){
   var a=b.GetComponent<AudioSource>();
   if(!a || !a.name.StartsWith("Field speaker")){
     var obj=new GameObject("Field speaker "+cue); obj.transform.SetParent(b.transform,false);
     a=obj.AddComponent<AudioSource>();a.playOnAwake=false;a.outputAudioMixerGroup=SilentSuns.Menu.GameAudio.EffectsGroup;a.spatialBlend=0;
   }
   a.clip=Resources.Load<AudioClip>("Trial/"+cue);
   if (!a.clip) { Object.Destroy(a.gameObject); return null; }
   a.pitch=pitch;a.loop=repeat;a.Play();
   string text = cue switch {
     "wrong"=>"Low buzz - rejected", "right"=>"Chime - reading accepted",
     "lock"=>"Cargo locks engage", "band"=>"Tone - band accepted", "cal"=>"Meter calibrates", _=>null };
   if(text!=null) SilentSuns.Menu.EquipmentCaption.Play(text);
   if(!repeat)Object.Destroy(a.gameObject,a.clip.length/pitch+.1f);return a;
 }
 public static IEnumerator Done(MinigameManager manager,IMinigame game,GameObject panel){
   yield return new WaitForSecondsRealtime(.8f); if(panel&&panel.activeSelf)manager.EndIfActive(game);
 }
 public static IEnumerator Sweep(Transform key,bool correct){
   var r=key as RectTransform;
   var bar=Plate(r,"Response",0,0,1,r.rect.height,correct?new Color(.3f,1,.8f,.29f):new Color(1,.47f,.16f,.54f));
   float t=0;
   while(t<.85f&&bar){
     float amount=correct?Mathf.Clamp01(t*5):1;
     bar.rectTransform.sizeDelta=new Vector2(amount*r.rect.width,r.rect.height);
     bar.rectTransform.anchoredPosition=new Vector2((amount-1)*r.rect.width*.5f,0);
     bar.canvasRenderer.SetAlpha(1-Mathf.SmoothStep(0,1,t/.85f));t+=Time.unscaledDeltaTime;yield return null;
   }
   if(bar)Object.Destroy(bar.gameObject);
 }
 public static IEnumerator Meter(Transform panel){
   var plate=Plate(panel,"Stability",-216,105,106,43,Well);
   for(int j=-5;j<=5;j++){
     float a=j*.16f;
     Plate(plate.transform,"Scale",44*Mathf.Sin(a),-30+44*Mathf.Cos(a),2,j%5==0?9:5,j==0?Signal:Ink).rectTransform.localRotation=Quaternion.Euler(0,0,-a*Mathf.Rad2Deg);
   }
   var n=Plate(plate.transform,"Needle",0,-17,2,30,Amber).rectTransform;n.pivot=new Vector2(.5f,0);float t=0;
   while(plate&&plate.gameObject.activeInHierarchy){n.localRotation=Quaternion.Euler(0,0,32*Mathf.Exp(-3*t)*Mathf.Cos(7*t)+2.5f*Mathf.Sin(5*t));t+=Time.deltaTime;yield return null;}
   if(plate)Object.Destroy(plate.gameObject);
 }
}