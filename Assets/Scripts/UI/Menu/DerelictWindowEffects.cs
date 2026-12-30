using UnityEngine;

namespace SilentSuns.Menu
{
    // All light comes from the encounter; the ship's own circuits stay off.
    public sealed class DerelictWindowEffects : MonoBehaviour
    {
        private Light spill, bounce;
        private readonly System.Collections.Generic.List<Light> portLights = new();
        private LineRenderer[] shafts;
        private ParticleSystem dust;
        private Material dustMaterial;
        private Vector3 aperture, outward, sideways;
        public float Strength { get; private set; }

        public void Configure(Vector3 window, Vector3 direction, Material haze)
        {
            aperture = window;
            outward = direction;
            sideways = Vector3.Cross(Vector3.up, outward);
            spill = MakeLight("External window light", window - outward * 1.2f, 10, true);
            bounce = MakeLight("Scattered window light", window - outward * 4, 9, false);
            // Each porthole has two nested rims. Give the pair one spill light
            // on its cabin side so the wave still has an edge to bend in blackout.
            var apertures = new System.Collections.Generic.List<Vector3> { window };
            foreach (var rim in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (rim.gameObject.scene != gameObject.scene || !rim.name.StartsWith("HatchWindow")) continue;
                var box = rim.bounds;
                if (apertures.Exists(p => (p-box.center).sqrMagnitude < 2.25f)) continue;
                apertures.Add(box.center);
                var normal = box.size.x < box.size.z ? Vector3.right : Vector3.forward;
                if (Vector3.Dot(window-box.center,normal)<0) normal = -normal;
                portLights.Add(MakeLight("Porthole spill",box.center+normal*1.85f,4.7f,false));
            }
            shafts = new LineRenderer[3];
            for (int i = 0; i < shafts.Length; i++)
            {
                var shaft = new GameObject("Window light shaft").AddComponent<LineRenderer>();
                shaft.transform.SetParent(transform, false);
                shaft.sharedMaterial = haze;
                shaft.positionCount = 2;
                shaft.useWorldSpace = true;
                shaft.startWidth = .22f;
                shaft.endWidth = 1.7f;
                Vector3 start = window - outward * .8f + sideways * (i - 1) * .17f;
                Vector3 end = window - outward * 7 + sideways * (i - 1) * 2.1f + Vector3.up * (i == 1 ? -1.1f : .4f);
                shaft.SetPosition(0, start);
                shaft.SetPosition(1, ClipShaft(start, end, shaft.endWidth * .5f));
                shafts[i] = shaft;
            }
            dust = new GameObject("Window dust").AddComponent<ParticleSystem>();
            dust.transform.SetParent(transform, false);
            dust.transform.position = window - outward * 3.2f;
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = dust.main;
            main.loop = true; main.duration = 12; main.startLifetime = 10;
            main.startSpeed = .035f; main.startSize = new ParticleSystem.MinMaxCurve(.012f,.028f);
            main.maxParticles = 65; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(.5f,.65f,.72f,.28f);
            var emission = dust.emission; emission.rateOverTime = 7;
            var shape = dust.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(3.2f,2.3f,4.2f);
            var velocity = dust.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = .035f; velocity.x = .02f;
            dustMaterial = new Material(haze); dustMaterial.SetFloat("_Beam",0);
            dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = dustMaterial;
            dust.Play();
            SetStrength(0,0);
        }

        private Vector3 ClipShaft(Vector3 start, Vector3 end, float radius)
        {
            Vector3 direction = (end - start).normalized;
            float length = Vector3.Distance(start, end);
            var ray = new Ray(start, direction);
            // The billboard has width: stop the whole shaft before solid geometry,
            // including monitor meshes that do not have interaction colliders.
            foreach (var surface in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (surface.gameObject.scene != gameObject.scene || !surface.enabled) continue;
                Bounds bounds = surface.bounds;
                bounds.Expand((radius + .04f) * 2);
                if (bounds.Contains(start)) continue;
                if (bounds.IntersectRay(ray, out float hit)) length = Mathf.Min(length, Mathf.Max(0, hit - .04f));
            }
            return start + direction * length;
        }

        private Light MakeLight(string label, Vector3 position, float range, bool shadows)
        {
            var lamp = new GameObject(label, typeof(Light)).GetComponent<Light>();
            lamp.transform.SetParent(transform, false); lamp.transform.position = position;
            lamp.type = LightType.Point; lamp.color = new Color(.48f,.65f,.72f);
            lamp.range = range; lamp.intensity = 0;
            lamp.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            lamp.shadowStrength = .8f;
            return lamp;
        }

        public void SetStrength(float value, float departure)
        {
            Strength = Mathf.Max(0,value);
            spill.intensity = Strength * 2.45f;
            bounce.intensity = Strength * .3f;
            spill.transform.position = aperture - outward * 1.2f - outward * departure * 2.1f;
            foreach (var shaft in shafts)
            {
                shaft.startColor = new Color(.45f,.62f,.7f,.085f * Strength);
                shaft.endColor = new Color(.3f,.45f,.55f,.012f * Strength);
            }
            var color = dust.colorOverLifetime;
            color.enabled = true;
            color.color = new Color(1,1,1,Mathf.Clamp01(Strength));
            var force = dust.forceOverLifetime;
            force.enabled = departure > 0;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = -outward.x * departure * 1.5f;
            force.z = -outward.z * departure * 1.5f;
        }
        public void SetResonance(float red, float age, float threat)
        {
            float sweep = GamePreferences.ReducedMotion ? 0 : Mathf.Sin(age * .27f) * .28f;
            spill.transform.position += sideways * sweep + Vector3.up * (Mathf.Sin(age * .19f) * .12f);
            Color cold = Color.Lerp(new Color(.32f,.49f,.57f), new Color(.27f,.4f,.46f), threat);
            Color tint = Color.Lerp(cold, new Color(.64f,.07f,.045f), Mathf.Clamp01(red * 2.1f));
            spill.color = tint;
            bounce.color = tint;
            spill.intensity *= .72f + red * 1.2f;
            bounce.intensity *= .7f + red * .65f;
            foreach (var lamp in portLights)
            {
                lamp.color = tint;
                lamp.intensity = spill.intensity * .77f;
            }
            var velocity = dust.velocityOverLifetime;
            velocity.x = .02f + (GamePreferences.ReducedMotion ? 0 : red * .22f);
            velocity.y = .035f + (GamePreferences.ReducedMotion ? 0 : red * .1f);
        }

        public void SetPaused(bool paused)
        {
            if (paused) dust.Pause(); else dust.Play();
        }
        private void OnDestroy() { if(dustMaterial != null) Destroy(dustMaterial); }
    }
}
