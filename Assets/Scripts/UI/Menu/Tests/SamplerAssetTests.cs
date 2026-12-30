using NUnit.Framework;
using UnityEngine;
namespace SilentSuns.Menu.Tests
{
    public partial class TerminalMenuTests
    {
        [Test] public void SamplerAssetsKeepTheirPivots()
        {
            var pocket=Resources.Load<GameObject>("SurveyKit/Sample-Pouch");
            Assert.IsNotNull(pocket);
            Assert.AreEqual(2,pocket.GetComponentsInChildren<MeshFilter>().Length);
            var lid=pocket.transform.Find("Foldover lid");
            Assert.IsNotNull(lid);
            Assert.That(lid.position.y,Is.EqualTo(.084f).Within(.001f));
            Assert.That(Mathf.Abs(lid.position.z),Is.EqualTo(.061f).Within(.001f));
            foreach (var file in new[]{"Field-Sampler","Mineral-Samples"})
            {
                var asset=Resources.Load<GameObject>("MineralBench/"+file);
                Assert.IsNotNull(asset);
                var meshes=asset.GetComponentsInChildren<MeshFilter>();
                Assert.AreEqual(file=="Field-Sampler"?6:5,meshes.Length);
                foreach(var m in meshes)
                {
                    Assert.IsNotNull(m.sharedMesh);
                    Assert.That(Vector3.Distance(Vector3.one,m.transform.lossyScale),Is.LessThan(.001f));
                    Assert.IsTrue(m.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Normal));
                }
                if(file=="Field-Sampler")
                {
                    foreach(string part in new[]{"Intake tray","Storage case","Case carriage","Extension rails","Scan head"})
                        Assert.IsNotNull(asset.transform.Find(part),part);
                    var tray=asset.transform.Find("Intake tray");
                    var box=asset.transform.Find("Storage case");
                    Assert.That(tray.position.y,Is.EqualTo(.975f).Within(.001f));
                    Assert.That(box.position.y,Is.LessThan(tray.position.y));
                    Assert.That(box.position.z,Is.EqualTo(tray.position.z).Within(.001f));
                }
                else foreach(string rock in new[]{"Dioptase","Pyrite","Azurite","Pink quartz","Sulfur"})
                    Assert.IsNotNull(asset.transform.Find(rock),rock);
            }
        }
    }
}
