#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SilentSuns.Menu.Tests
{
    public class PhysicalHardwareReview
    {
        [UnityTest]
        public IEnumerator VerifyFieldMechanisms()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                "Assets/Scenes/FieldHardwareReview.unity",new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            var rig=GameObject.Find("Hardware preview").GetComponent("FieldHardwarePreview");
            var camera=GameObject.Find("Camera").GetComponent<Camera>();
            object Invoke(object target,string method,params object[] args)=>target.GetType().GetMethod(method).Invoke(target,args);
            rig.GetType().GetField("manual").SetValue(rig,true);
            for(int i=0;i<3;i++)
            {
                Invoke(rig,"Select",i);
                yield return null;
                var machine=(Component)rig.GetType().GetProperty("Current").GetValue(rig);
                string id=machine.name;
                var controls=machine.GetComponentsInChildren<BoxCollider>();
                bool Hit(string key, int sign=1)
                {
                    Physics.SyncTransforms();
                    var c=controls.Single(x=>x.name==key);
                    var point=camera.WorldToViewportPoint(c.bounds.center);
                    Assert.IsTrue(point.x>0 && point.x<1 && point.y>0 && point.y<1 && point.z>0,key);
                    var ray=camera.ViewportPointToRay(point);
                    Assert.IsTrue(Physics.Raycast(ray,out var hit,6),key);
                    Assert.AreSame(c,hit.collider,key);
                    return (bool)Invoke(rig,"TryControl",ray,sign);
                }
                void Move(string key,int dir=1)=>Assert.IsTrue(Hit(key,dir),key);
                void Step(float dt)=>Invoke(machine,"Tick",dt);
                if(i==0)
                {
                    Assert.IsFalse(Hit("Eject"));
                    for(int k=0;k<5;k++)Move("Regulator");
                    Step(1.4f);
                    Assert.AreEqual(0,machine.GetType().GetProperty("Pressure").GetValue(machine));
                    Move("Brake");
                }
                if(i==1) Assert.IsFalse(Hit("LeftTrim"));
                if(i==2) Assert.IsFalse(Hit("PortValve"));
                Invoke(machine,"ResetMachine");
                int duration=i==0?236:i==1?145:153;
                for(int t=0;t<duration;t++)
                {
                    if(i==0)
                    {
                        if(t==13||t==22||t==31||t==137||t==146)Move("Regulator");
                        if(t==84)Move("Regulator",-1);
                        if(t==194)Move("Eject");
                    }
                    if(i==1)
                    {
                        if(t==15)Move("Clutch");
                        if(t==39)Move("LeftTrim");
                        if(t==63)Move("RightTrim",-1);
                        if(t==84)Move("Cycle");
                    }
                    if(i==2)
                    {
                        if(t==12||t==30||t==48)Move("HandPump");
                        if(t==70||t==94)Move("PortValve");
                        if(t==117)Move("StarboardValve");
                    }
                    Step(1f/24);
                }
                Assert.IsTrue((bool)machine.GetType().GetProperty("Complete").GetValue(machine),id);
                Assert.AreEqual(0,machine.GetType().GetProperty("Failures").GetValue(machine),id);
            }
        }
    }
}
#endif
