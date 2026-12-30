using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SilentSuns.Menu
{
    public sealed class DerelictResonance : MonoBehaviour
    {
        private DerelictRipple ripple;
        private AudioSource source;
        private float[] envelope;
        private readonly Vector4[] audioHistory=new Vector4[96];
        private float soundTime=-1;
        private readonly List<int> peaks = new();
        private int nextPeak;
        private float redAge = 10, previousAge=10, departureAge=-1;
        public float WaveAge => redAge;
        public void BeginRoar()
        { previousAge=redAge; redAge=0; if(peaks.Count>0 && peaks[0]<SamplesPerSecond*.5f) nextPeak=1; }
        public void BeginDeparture(Vector3 direction,float launchTime,float clearance)
        { departureAge=0; ripple.BeginDeparture(direction,launchTime,clearance); }
        public void SetTransit(float inside,Vector4 band,float age,float passTime,bool apparition)
        {
            handoff = 1 - Mathf.SmoothStep(0,1,inside/3.8f);
            ripple.SetTransit(inside,band,age,passTime,apparition);
        }
        public float ScreenResponse(Bounds bounds,float audible)
        { return ripple.ScreenResponse(bounds,redAge,previousAge,departureAge,audible); }
        public float VisorResponse(Vector2 viewport)
        { return ripple.VisorResponse(viewport, redAge, previousAge, departureAge, departureAge < 0 ? 1 : 0); }
        private const float SamplesPerSecond = 20;
        public float Strength { get; private set; }
        public float RedPulse { get; private set; }
        public float Fire { get; private set; }
        private float flameTime, afterglow, surge, handoff = 1;
        public int PeakCount => peaks.Count;
        public int PeaksPlayed => nextPeak;
        public float ArrivalProgress
        {
            get
            {
                if(source==null || source.clip==null || !source.isPlaying) return 0;
                float seconds=source.timeSamples/(float)source.clip.frequency;
                float start=0;
                // Start quietly before each detected onset, then crest as its wave crosses the cabin.
                foreach(int peak in peaks)
                {
                    float onset=Mathf.Max(0,peak/SamplesPerSecond-.22f);
                    if(onset>seconds) break;
                    start=onset;
                }
                float age=(seconds-start)/Mathf.Max(.01f,source.pitch);
                return Mathf.SmoothStep(0,1,age/1.45f);
            }
        }


        public void Configure(AudioSource audio, Material rippleMaterial, Camera camera, Vector3 window)
        {
            source = audio;
            var clip = audio.clip;
            if (clip != null)
            {
                var samples = new float[clip.samples * clip.channels];
                if (clip.GetData(samples, 0))
                {
                    int block = Mathf.RoundToInt(clip.frequency / SamplesPerSecond) * clip.channels;
                    envelope = new float[Mathf.CeilToInt(samples.Length / (float)block)];
                    float maximum = .0001f;
                    for (int i = 0; i < envelope.Length; i++)
                    {
                        float sum = 0; int end = Mathf.Min(samples.Length, (i + 1) * block);
                        for (int j = i * block; j < end; j++) sum += samples[j] * samples[j];
                        envelope[i] = Mathf.Sqrt(sum / (end - i * block));
                        maximum = Mathf.Max(maximum, envelope[i]);
                    }
                    for (int i = 0; i < envelope.Length; i++) envelope[i] /= maximum;
                    // Trigger at each swell's onset; wait for a quiet gap before rearming.
                    bool armed=true;
                    int quiet=0;
                    for(int i=0;i<envelope.Length;i++)
                    {
                        quiet=envelope[i]<.16f?quiet+1:0;
                        if(quiet>=6) armed=true;
                        if(armed && envelope[i]>=.3f) { peaks.Add(i); armed=false; }
                    }
                }
            }
            ripple = gameObject.AddComponent<DerelictRipple>();
            ripple.Configure(camera, window, rippleMaterial);
        }

        private float ReadEnvelope(float seconds)
        {
            if(envelope==null || seconds<0) return 0;
            float sample=seconds*SamplesPerSecond;
            int index=Mathf.FloorToInt(sample);
            if(index>=envelope.Length) return 0;
            return Mathf.Lerp(envelope[index],envelope[Mathf.Min(index+1,envelope.Length-1)],sample-index);
        }

        private Vector4 ReadPressure(float seconds,float audible)
        {
            if(seconds<0) return Vector4.zero;
            float fast=(ReadEnvelope(seconds-.035f)+2*ReadEnvelope(seconds)+ReadEnvelope(seconds+.035f))*.25f;
            float slow=0;
            for(int i=-4;i<=4;i++) slow+=ReadEnvelope(seconds+i*.065f)/9f;
            float energy=Mathf.SmoothStep(0,1,Mathf.Clamp01((fast-.1f)/.85f));
            // Preserve the recorded throbs instead of adding a free-running oscillator.
            float throb=Mathf.Clamp((fast-slow)*6,-1,1)*energy;
            return new Vector4(energy*audible,throb*audible,0,0);
        }

        public void Tick(float dt, float audible, bool allowNewPeaks)
        {
            bool playing=source!=null && source.isPlaying && envelope!=null;
            if(playing)
            {
                soundTime=source.timeSamples/(float)source.clip.frequency;
                float sample=soundTime*SamplesPerSecond;
                while(nextPeak<peaks.Count && sample>=peaks[nextPeak])
                {
                    if(allowNewPeaks && audible>.25f) { previousAge=redAge; redAge=0; }
                    nextPeak++;
                }
            }
            else if(soundTime>=0) soundTime+=dt*source.pitch;
            Vector4 pressure=playing?ReadPressure(soundTime,audible):Vector4.zero;
            float target=Mathf.Clamp01(pressure.x+pressure.y*.65f);
            Strength=Mathf.Lerp(Strength,target,1-Mathf.Exp(-dt*22));
            for(int i=0;i<audioHistory.Length;i++)
                audioHistory[i]=soundTime<0?Vector4.zero:ReadPressure(soundTime-i/30f*source.pitch,audible);
            redAge+=dt; previousAge+=dt;
            if(departureAge>=0) departureAge+=dt;
            RedPulse=Strength*.52f;
            if(GamePreferences.ReducedMotion) RedPulse*=.55f;
            // Follow the same pressure peaks as the distortion. Give the fire
            // a softer release and hold only the last swell until glass contact.
            bool steady = GamePreferences.SteadyLights || GamePreferences.ReducedMotion;
            flameTime += dt * (steady ? .2f : 1f);
            afterglow = Mathf.Lerp(afterglow,Strength,1-Mathf.Exp(-dt*(Strength>afterglow?10:3.5f)));
            if (peaks.Count>1 && nextPeak==peaks.Count)
                surge = Mathf.MoveTowards(surge,1,dt*1.22f);
            float lift = Mathf.SmoothStep(0,1,surge);
            float launch = departureAge<0 ? 0 : Mathf.SmoothStep(0,1,departureAge/.65f);
            float flicker = Mathf.Lerp(.27f,.47f,Mathf.Clamp01((nextPeak-1)/3f))*afterglow;
            Fire = (flicker+lift*(.60f+.45f*afterglow+.35f*launch))*handoff*(steady ? .3f : 1f);
            ripple.SetFire(Fire, lift, flameTime);
            ripple.SetAudioHistory(audioHistory);
            ripple.Tick(redAge,previousAge,Strength,departureAge);
        }

    }
}
