using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace SilentSuns.Menu.Tests
{
    public class SurveyStrideTests
    {
        [Test, Category("Surface")]
        public void SuitRigAndMotionImport()
        {
            const string path = "SurveyKit/SurveyBody";
            var model = Resources.Load<GameObject>(path);
            Assert.IsNotNull(model);
            var rig = Object.Instantiate(model);
            try
            {
                var animator = rig.GetComponentInChildren<Animator>();
                if (animator) animator.enabled = false;
                var clips = Resources.LoadAll<AnimationClip>(path);
                var nodes = rig.GetComponentsInChildren<Transform>();
                var skins = rig.GetComponentsInChildren<SkinnedMeshRenderer>();
                Assert.AreEqual(26, skins.Length);
                foreach (var skin in skins)
                {
                    Assert.IsTrue(skin.bones.Length > 0 && skin.bones.All(b => b != null), skin.name);
                    Assert.AreEqual(skin.sharedMesh.bindposes.Length, skin.bones.Length);
                }
                var walk = clips.Single(c => c.name.EndsWith("walk"));
                var idle = clips.Single(c => c.name.EndsWith("idle"));
                Assert.That(walk.length, Is.EqualTo(1).Within(.001f));
                Assert.That(idle.length, Is.EqualTo(5).Within(.001f));
                Transform Joint(string name) => nodes.Single(t => t.name == name);
                Transform left = Joint("foot_L"), right = Joint("foot_R");
                foreach (var clip in new[] { idle, walk })
                {
                    clip.SampleAnimation(rig, 0);
                    var start = nodes.Select(t => (t.localPosition, t.localRotation)).ToArray();
                    clip.SampleAnimation(rig, clip.length * .25f);
                    Assert.Greater(Vector3.Distance(Joint("hips").localPosition,
                        start[System.Array.IndexOf(nodes, Joint("hips"))].localPosition), .0001f);
                    clip.SampleAnimation(rig, clip.length);
                    for (int i = 0; i < nodes.Length; i++)
                    {
                        Assert.Less(Vector3.Distance(start[i].localPosition, nodes[i].localPosition), .001f, nodes[i].name);
                        Assert.Less(Quaternion.Angle(start[i].localRotation, nodes[i].localRotation), .15f, nodes[i].name);
                    }
                }
                Assert.Greater(left.position.z - right.position.z, .36f);
                walk.SampleAnimation(rig, .5f);
                Assert.Greater(right.position.z - left.position.z, .36f);
                Assert.Less(left.position.x, right.position.x);
                Assert.Less(rig.transform.position.sqrMagnitude, .0001f);
            }
            finally { Object.Destroy(rig); }
        }
    }
}
