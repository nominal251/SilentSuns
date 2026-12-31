using UnityEngine;

namespace SilentSuns.Menu
{
    public sealed class LandingCourse
    {
        public enum Result { None, Clear, Strike, Aborted, Landed }
        public const int Levels = 5;
        public const float ShipRadius = .086f;
        public const float PadRadius = .235f;
        // At the crossing, one scope radius equals one unit on the rock face.
        // The last part of the leg is the fly-through, after contact is resolved.
        public const float Crossing = .76f;
        internal const int Samples=128;
        internal readonly Color32[] Profile=new Color32[(Levels+1)*Samples];
        readonly Vector2[] rim=new Vector2[(Levels+1)*Samples];
        static readonly float[] timing = {1.21f,1.12f,1.02f,.93f,.87f,.85f};
        readonly float seconds;
        Vector2 velocity;
        float commandedAngle, headingAngle;
        public Vector2 Heading => new Vector2(Mathf.Sin(headingAngle*Mathf.Deg2Rad),Mathf.Cos(headingAngle*Mathf.Deg2Rad));
        float elapsed, dwell, feedback, levelStart = 1;
        bool damaged;
        public int Layer { get; private set; }
        public int Hull { get; private set; } = 3;
        public Vector2 Ship { get; private set; }
        public Vector2 Velocity => velocity;
        public bool Final => Layer == Levels;
        public bool Started { get; private set; }
        public bool Aborted => Hull == 0;
        public bool Landed { get; private set; }
        float LegDuration => seconds * timing[Layer];
        public float DropRate => !Started || Phase>=1 ? 0 : (levelStart-(Final ? .06f : 1-.9f*(Layer+1)/Levels))/LegDuration;
        public float Phase => Mathf.Clamp01(elapsed / LegDuration);
        public float Distance => Layer+Phase;
        public float Hold => Mathf.Min(Phase,Mathf.Clamp01(dwell / .55f));
        public float Height => Landed ? 0 : Mathf.Lerp(levelStart, Final ? .06f : 1 - .9f*(Layer+1)/Levels, Phase);
        public float Flash => feedback / .45f;
        public Result Last { get; private set; }
        public Vector2 Impact { get; private set; }
        public bool LinedUp => Ship.sqrMagnitude <= PadRadius*PadRadius;
        public bool Passed => Phase >= Crossing;
        public bool Threat => !Final && !Passed && !Fits(Ship);

        // Test pilots steer to one of the openings. Gameplay never steers for the player.
        public Vector2 Target => Final ? Vector2.zero : (Vector2)Openings[Layer];
        internal readonly Vector4[] Openings = new Vector4[Levels+1];
        internal readonly Vector4[] Axes = new Vector4[Levels];

        public LandingCourse(float duration,float bearing) : this(duration,bearing,System.Guid.NewGuid().GetHashCode()) {}

        // Use a private sequence so terrain generation and other random events are unaffected.
        public LandingCourse(float duration,float bearing,int seed)
        {
            seconds = Mathf.Max(1.95f,duration / (Levels+1));
            var random = new System.Random(seed);
            float Range(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
            Vector2 previous=Vector2.zero;
            for(int i=0;i<Levels;i++)
            {
                // A quarter turn is always reachable, even from the alternate entrance.
                // Sample across the whole scope first so the route can cut across the
                // centre, change direction, and vary its distance from the rim.
                Vector2 centre=Vector2.Perpendicular(previous).normalized*.63f;
                for(int attempt=0;attempt<32;attempt++)
                {
                    float angle=(bearing+Range(0,360))*Mathf.Deg2Rad;
                    var point=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*Range(i<2 ? .52f : .39f,.64f);
                    if(i>0)
                    {
                        // The largest pair of irregular rims spans less than .69.
                        // No stationary position should fit two consecutive layers.
                        float travel=Vector2.Distance(previous,point);
                        if(travel<.70f || travel>1.16f)continue;
                        if(i==1 && Vector2.Distance(-previous,point)<.70f)continue;
                        if(i>=2 && Vector2.Distance((Vector2)Openings[i-2],point)<.38f)continue;
                    }
                    centre=point;
                    break;
                }
                float width=Range(.217f,.245f)-i*.009f;
                float height=Range(.24f,.27f)-i*.01f;
                Openings[i]=new Vector4(centre.x,centre.y,width,height);
                float tilt=Range(0,Mathf.PI);
                Axes[i]=new Vector4(Mathf.Cos(tilt),Mathf.Sin(tilt),0,0);
                previous=centre;
            }
            var first=Openings[0];
            Openings[Levels]=new Vector4(-first.x,-first.y,first.z,first.w);
            for(int i=0;i<=Levels;i++) BuildRim(i,Range(0,6.28f),Range(0,6.28f));
        }

        // A periodic silhouette per opening. Both the contour texture and contact
        // polygon use the same quantized radii, including the wrap across zero.
        void BuildRim(int index,float seed,float phase)
        {
            Vector4 opening=Openings[index];
            int layer=index%Levels;
            Vector2 axis=Axes[layer], up=Vector2.Perpendicular(axis);
            for(int i=0;i<Samples;i++)
            {
                float t=i*(Mathf.PI*2/Samples);
                float shape=.122f*Mathf.Sin(3*t+seed)+.081f*Mathf.Cos(5*t+phase)
                    +.042f*Mathf.Sin(8*t-phase)+.021f*Mathf.Cos(13*t+seed);
                if(layer==0 || layer>=3) shape+=.018f*Mathf.Sin(21*t+phase);
                int k=index*Samples+i;
                byte value=(byte)Mathf.RoundToInt((.5f+shape)*255);
                Profile[k]=new Color32(value,0,0,255);
                float radius=.5f+value/255f;
                rim[k]=(Vector2)opening+radius*(axis*(opening.z*Mathf.Cos(t))+up*(opening.w*Mathf.Sin(t)));
            }
        }

        bool Inside(Vector2 p,int index)
        {
            bool inside=false;
            int start=index*Samples;
            Vector2 a=rim[start+Samples-1];
            for(int i=0;i<Samples;i++)
            {
                var b=rim[start+i];
                var ab=b-a;
                // The centre pip is the collision point, including for the alternate opening.
                if((a.y>p.y)!=(b.y>p.y) && p.x<a.x+ab.x*(p.y-a.y)/ab.y)inside=!inside;
                a=b;
            }
            return inside;
        }

        public bool Fits(Vector2 p) => Final ? p.magnitude<=PadRadius :
            Inside(p,Layer) || (Layer==0 && Inside(p,Levels));

        public Result Step(Vector2 steer,float dt)
        {
            if (dt <= 0 || Landed || Aborted) return Result.None;
            if (!Started && steer.sqrMagnitude < .018f) return Result.None;
            Started = true;
            // Sample the crossing at the same depth even on slow frames.
            int count=Mathf.CeilToInt(dt*90);
            Result result=Result.None;
            for(int i=0;i<count && !Landed && !Aborted;i++)
            {
                var next=Advance(Vector2.ClampMagnitude(steer,1),dt/count);
                if(next!=Result.None)result=next;
            }
            return result;
        }

        Result Advance(Vector2 steer,float dt)
        {
            feedback=Mathf.Max(0,feedback-dt);
            if (steer.sqrMagnitude>=.018f)
                commandedAngle=Mathf.Atan2(steer.x,steer.y)*Mathf.Rad2Deg;
            headingAngle=Mathf.MoveTowardsAngle(headingAngle,commandedAngle,dt*680);
            velocity=Vector2.MoveTowards(velocity,steer*1.65f,dt*16);
            Ship=Vector2.ClampMagnitude(Ship+velocity*dt,1-ShipRadius-.018f);
            bool crossed=Passed;
            elapsed+=dt;
            if (Final)
            {
                dwell=LinedUp ? dwell+dt : 0;
                if (Hold < 1) return Result.None;
                Landed=true;
                return Last=Result.Landed;
            }
            if (!crossed && Passed && !Fits(Ship))
            {
                Impact=Ship;
                feedback=.45f;
                damaged=true;
                if (--Hull == 0) return Last=Result.Aborted;
                return Last=Result.Strike;
            }
            if (Phase<1) return Result.None;
            levelStart=Height;
            elapsed=0;
            Layer++;
            bool clear=!damaged;
            damaged=false;
            if(!clear)return Result.None;
            feedback=.45f;
            return Last=Result.Clear;
        }
    }
}
