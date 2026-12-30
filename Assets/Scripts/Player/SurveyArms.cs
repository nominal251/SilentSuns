using UnityEngine;

// Arm solving lives on the same skinned body and runs after Minimap has
// positioned the physical receiver. There are no hands parented to the UI.
public sealed partial class SurveyLegs
{
    private sealed class Arm
    {
        private readonly Transform upper, elbow, wrist, socket;
        private readonly float upperLength, foreLength, side;
        private readonly Quaternion foreInGrip, handInGrip, upperInGrip;
        private readonly Vector3 upperAxis;
        private readonly Vector3 armAxis, palmAxis, indexPadLocal;
        private readonly Quaternion inversePalm;
        // Rotating about the rail alone stops gathering the fingers once
        // they curl. Bring the knuckles together across the palm as well.
        private readonly Vector3[] gather = new Vector3[4];
        private readonly Transform[] fingers = new Transform[15];
        private readonly Quaternion[] closed = new Quaternion[15];

        // The bind pose wraps a straight rail. Measure the bend axes in
        // each phalanx's local frame once, including the mirrored glove.
        private readonly Vector3[] flex = new Vector3[15], spread = new Vector3[15];

        public Arm(Transform chest, string suffix, float side)
        {
            this.side = side;
            upper = chest.Find("shoulder_" + suffix + "/upperarm_" + suffix);
            elbow = upper.Find("forearm_" + suffix);
            wrist = elbow.Find("hand_" + suffix);
            socket = wrist.Find("Rail_" + suffix);
            upperLength = Vector3.Distance(upper.position, elbow.position);
            foreLength = Vector3.Distance(elbow.position, wrist.position);
            handInGrip = Quaternion.Inverse(socket.rotation) * wrist.rotation;
            foreInGrip = Quaternion.Inverse(socket.rotation) * elbow.rotation;
            upperInGrip = Quaternion.Inverse(socket.rotation) * upper.rotation;
            upperAxis = socket.InverseTransformDirection((elbow.position-upper.position).normalized);
            armAxis = socket.InverseTransformDirection((wrist.position - elbow.position).normalized);
            int i = 0;
            foreach (string digit in new[] { "index", "middle", "ring", "pinky", "thumb" })
            {
                var bone = wrist;
                for (int j = 1; j <= 3; ++j)
                {
                    bone = bone.Find(digit + "_0" + j + "_" + suffix);
                    fingers[i] = bone;
                    flex[i] = bone.InverseTransformDirection(socket.up * (digit == "thumb" ? side : -side));
                    spread[i] = bone.InverseTransformDirection(digit == "thumb" ? socket.forward * side : socket.right);
                    if (j == 1 && i < 12)
                        gather[i/3] = bone.InverseTransformDirection(socket.forward * side);
                    closed[i++] = bone.localRotation;
                }
            }
            // Centre of the end pad on the skinned index, in the rail pose.
            // Track the last joint even when it curls independently.
            var pad = new Vector3(-.0226f * side, .0016f, .0068f);
            indexPadLocal = fingers[2].InverseTransformDirection(socket.TransformDirection(pad));
            palmAxis = socket.InverseTransformDirection((fingers[3].position - wrist.position).normalized);
            var thumbSide = socket.InverseTransformDirection(fingers[0].position - fingers[9].position);
            inversePalm = Quaternion.Inverse(Quaternion.LookRotation(palmAxis, thumbSide));
        }

        // Offsets from the rail grip, in degrees at the base, middle and
        // tip. The two longer fingers have a reverse bend in the source mesh.
        static readonly Vector3[] restBends = {
            new(-7, -10, -9), new(-8, -14, 34), new(-7, -12, 36), new(-4, -9, -4)
        };

        static Vector3 GripBends(int digit, float curl) =>
            restBends[digit] + new Vector3(.34f, .43f, .23f) * curl;

        void Finger(int digit, float curl, float bringIn) =>
            SetFinger(digit, GripBends(digit, curl), bringIn);

        void SetFinger(int digit, Vector3 bends, float bringIn, float weight = 1f, float converge = 0f, bool fitted = false)
        {
            // Offsets from the baked glove, not absolute joint angles.
            // Let the pad follow the middle joint. Only the pointing index
            // straightens fully. Limit the hook on a narrow handle.
            float flexion = Mathf.InverseLerp(-31f, 18f, bends.y);
            float minimum = digit switch
            {
                0 => Mathf.Lerp(-10, 32, Mathf.Sqrt(flexion)),
                1 => Mathf.Lerp(31, 56, flexion),
                2 => Mathf.Lerp(34, 59, flexion),
                _ => Mathf.Lerp(4, 36, flexion)
            };
            if (!fitted) bends.z = Mathf.Clamp(bends.z, minimum, minimum + 14f);
            int first = digit * 3;
            for (int j = 0; j < 3; ++j)
            {
                int i = first + j;
                Quaternion bend = Quaternion.AngleAxis(bends[j], flex[i]);
                if (j == 0)
                    bend = Quaternion.AngleAxis(converge, gather[digit])
                        * Quaternion.AngleAxis(bringIn, spread[i]) * bend;
                var target = closed[i] * bend;
                fingers[i].localRotation = weight >= 1 ? target :
                    Quaternion.Slerp(fingers[i].localRotation, target, weight);
            }
        }

        // These angles undo the handle grip built into the glove. The
        // middle and ring fingertips have different bind axes from the index.
        static readonly Vector3[] relaxed = {
            new(-6, -22, -3), new(-8, -26, 34), new(-8, -24, 36), new(-7, -18, -3)
        };

        // Add a small bend at the knuckles and middle joints. Keep the
        // fingertips loose and the index slightly more open than the pinky.
        static readonly Vector3[] runningBend = {
            new(23, 24, 29), new(25, 28, 19), new(26, 28, 20), new(27, 27, 29)
        };

        // The glove splays as it closes. Guide the outer fingers toward
        // the middle without twisting the last two joints.
        static readonly float[] runningSpread = { -1, -6, -11, -17 };

        void Thumb(float across, float tuck, float hook = 0f)
        {
            for (int j = 0; j < 3; ++j)
            {
                int i = 12 + j;
                float amount = j == 0 ? .56f : j == 1 ? .29f : .15f;
                fingers[i].localRotation = closed[i] * Quaternion.AngleAxis(j == 0 ? tuck : 0, spread[i])
                    * Quaternion.AngleAxis(across * amount + hook * (j == 0 ? 0 : j == 1 ? .6f : .4f), flex[i]);
            }
        }

        // Use the palm and the row of knuckles as the hand's anatomical frame.
        // The handset rail runs diagonally through the palm in the source rig.
        public void Swing(Transform root, Vector2 step, float pace, float run)
        {
            var outwards = root.right * side;
            float forward = step.x * side;
            float follow = step.y * side;
            // Drive from the shoulder. Peak elbow flexion comes slightly
            // after the forward swing, then opens on the return stroke.
            float shoulder = Mathf.Lerp(-8 + 2 * pace + 23 * forward - 4 * follow,
                -22 + 37 * forward - 6 * follow, run);
            float bend = Mathf.Lerp(16 + 5 * pace + 6 * forward + 8 * follow,
                78 + 17 * forward + 15 * follow, run);
            float fore = shoulder + bend;
            Vector3 Down(float degrees) => Quaternion.AngleAxis(-degrees, root.right) * -root.up;

            // Keep the elbow close to the ribs. Track outside the belt
            // until the glove clears the top, then arc toward the chest.
            float pass = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-1f, .4f, forward));
            float moving = Mathf.SmoothStep(0, 1, pace * 1.65f);
            float elbowOut = Mathf.Lerp(.27f, .27f + .25f * pass + .125f * run, moving);
            float clear = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(61, 119, fore));
            float foreOut = Mathf.Lerp(.105f, .13f + .155f * pass + (side < 0 ? .036f : 0), moving);
            foreOut = Mathf.Lerp(foreOut, -.255f, clear);
            var sleeve = (Down(shoulder) + outwards * elbowOut).normalized;
            var lower = (Down(fore) + outwards * foreOut).normalized;
            var hand = Down(fore + 1 + 4 * follow) + outwards * (foreOut - .045f);
            // Thumbs lead. Keep the palms turned toward the legs even as
            // the elbow bends. Let the fingers trail slightly on reversal.
            var thumb = Down(fore + 90);
            var frame = Quaternion.LookRotation(lower, thumb) * Quaternion.AngleAxis(side * (10 + 10 * run), Vector3.forward);
            var handFrame = Quaternion.LookRotation(hand, thumb) *
                Quaternion.AngleAxis(side * (7 + 3 * forward + 14 * run), Vector3.forward);
            upper.rotation = Quaternion.FromToRotation(elbow.position - upper.position, sleeve) * upper.rotation;
            var orientation = frame * inversePalm;
            elbow.rotation = Quaternion.FromToRotation(orientation * armAxis, lower) * orientation * foreInGrip;
            wrist.rotation = handFrame * inversePalm * handInGrip;

            // Blend once with running speed. The arm swings independently
            // so the hand never opens and closes with individual strides.
            float grip = Mathf.SmoothStep(0, 1, run);
            for (int i = 0; i < relaxed.Length; ++i)
            {
                float gatherAngle = i switch { 0 => 9, 1 => 3, 2 => -3, _ => -11 - 6*grip };
                SetFinger(i, relaxed[i] + runningBend[i] * grip,
                    Mathf.Lerp(-4 - 3*i, runningSpread[i], grip), converge: gatherAngle);
            }
            Thumb(Mathf.Lerp(38, 49, grip), -9, 8*grip);
        }

        // Ease into the wrist limit as a load turns over, without a hard stop.
        static Vector3 FollowPalm(Vector3 palm, Vector3 direction)
        {
            const float limit = .30f;
            float angle = Vector3.Angle(palm,direction)*Mathf.Deg2Rad;
            float bend = limit * angle / Mathf.Sqrt(limit*limit + angle*angle);
            return Vector3.RotateTowards(palm,direction,bend,0);
        }

        // Equipment remains in world space. Solve back from the contact on
        // the glove so rolling a handle can't drag the fingertips off it.
        void Seat(Quaternion frame, Vector3 contact, Vector3 offset, Vector3 approach,
            Vector3 sleeve, float physical = 0, bool longReach = false)
        {
            var camera = Camera.main;
            var aim = approach.normalized;
            if (camera)
            {
                var view = camera.transform;
                var at = view.InverseTransformDirection(contact - view.position);
                // Rest the elbow below the controls, on its own side of the screen.
                var rise = Mathf.Clamp(.52f + at.y * .54f,.24f,.73f);
                var across = Mathf.Clamp(at.x * .57f - side * .46f,-.66f,.66f);
                aim = view.TransformDirection(across,rise,.76f).normalized;
                sleeve = view.TransformDirection(-side*.21f,.68f,.74f);
                if (longReach)
                {
                    aim = view.TransformDirection(-side*.12f,1,.24f).normalized;
                    sleeve = view.TransformDirection(-side*.1f,.93f,.41f);
                }
                // In a locked instrument view, a tall console can put the
                // control beyond arm's length. Stay on its sightline.
                if (physical < 1 && at.z > .66f)
                {
                    float depth = .66f + .115f * (1 - Mathf.Exp(-8.7f*(at.z-.66f)));
                    contact = view.position + (contact-view.position)*Mathf.Lerp(depth/at.z,1,physical);
                }
            }
            var palm = frame * palmAxis;
            if (physical < 1)
            {
                var aligned = Vector3.Slerp(Vector3.RotateTowards(aim,palm,.54f,0),palm,physical);
                frame = Quaternion.FromToRotation(palm,aligned) * frame;
                palm = aligned;
            }
            var lower = FollowPalm(palm,aim);
            var end = contact - frame*offset;
            var upperDir = (sleeve.normalized + .21f*lower).normalized;
            SeatArm(frame, end, lower, upperDir);
        }

        void SeatArm(Quaternion frame, Vector3 end, Vector3 lower, Vector3 upperDir, float shoulderRoll = 0f)
        {
            var joint = end - lower*foreLength;
            // Move the collar with the upper arm. Both bones have sleeve weights.
            upper.parent.position += joint - upperDir*upperLength - upper.position;
            var sleeve = shoulderRoll == 0 ? frame : Quaternion.AngleAxis(shoulderRoll,lower) * frame;
            upper.rotation = Quaternion.FromToRotation(sleeve*upperAxis,upperDir)*sleeve*upperInGrip;
            elbow.rotation = Quaternion.FromToRotation(frame*armAxis,lower)*frame*foreInGrip;
            wrist.rotation = frame*handInGrip;
        }

        Vector3 IndexPad()
        {
            var pad = fingers[2].position + fingers[2].TransformDirection(indexPadLocal);
            return socket.InverseTransformDirection(pad - wrist.position);
        }

        // Keep a single extended finger for a button. Curl from the little
        // finger inwards as the palm moves from a catch to a load.
        internal void Reach(Quaternion frame, Vector3 contact, Vector3 palm, Vector3 fore,
            Vector3 sleeve, float wrap, float press, float pinch, float relax, float physical = 0)
        {
            for (int i=0;i<4;i++)
            {
                float curl = Mathf.SmoothStep(0,1,(wrap-(3-i)*.042f)/.874f);
                var ready = i==0 ? new Vector3(-12,-31,-14) + new Vector3(1,3,2)*press :
                    GripBends(i,70+5*i);
                var loose = relaxed[i] + runningBend[i]*.46f;
                ready = Vector3.Lerp(ready,loose,side < 0 ? 1 : .68f*relax);
                var hold = GripBends(i,side < 0 ? 78+i*3 : CartridgeCurl(i));
                // The disk is flat. Keep the pads on the back face, with
                // the thumb pinching the label side of the rim.
                var disk = GripBends(i,i switch {0=>68,1=>56,2=>54,_=>59});
                SetFinger(i,Vector3.Lerp(ready,Vector3.Lerp(hold,disk,pinch),curl),
                    Mathf.Lerp(i==0 ? -12 : -3-i,-2-i*2,curl));
            }
            float thumb = side < 0 ? 33 : Mathf.Lerp(30,40,pinch);
            Thumb(Mathf.Lerp(27,thumb,wrap),Mathf.Lerp(-12,-3,wrap),wrap*(11-7*pinch));
            var offset = Vector3.Lerp(IndexPad(),palm,side<0 ? 1 : wrap);
            Seat(frame,contact,offset,fore,sleeve,physical);
        }

        // Keep three pads on the flat side wall and oppose them with
        // the thumb on the front lip, both in the locker and at the socket.
        internal static readonly Quaternion CartridgeRotation = Quaternion.Euler(6,28,3);
        static float CartridgeCurl(int digit) => digit switch { 0 => 83, 1 => 34, 2 => 45, _ => 65 };

        // Rotate around the spindle, then release the thumb before taking
        // the side rail. Both poses use the same contact reference.
        internal void TurnGrip(Transform plane, Vector3 center, float degrees, float spread,
            float approach, float toSide, Quaternion module, float pointRoll)
        {
            var axis = plane.rotation*Quaternion.AngleAxis(degrees,Vector3.forward);
            var hold = axis*Quaternion.LookRotation(new Vector3(0,1,.48f),Vector3.left);
            var point = PointFrame(plane,pointRoll,0,0);
            var sideFrame = module*CartridgeRotation;
            var frame = Quaternion.Slerp(Quaternion.Slerp(point,hold,approach),sideFrame,toSide);
            float open = Mathf.Sin(Mathf.PI*toSide);
            for (int i=0;i<4;i++)
            {
                var finger = i==0 ? new Vector3(-12,-31,-14) : GripBends(i,70+5*i);
                float bend = i switch {0=>59+11*spread,1=>54+10*spread,2=>73,_=>78};
                var curl = GripBends(i,Mathf.Lerp(bend,CartridgeCurl(i),toSide) - 38*open);
                SetFinger(i,Vector3.Lerp(finger,curl,approach),Mathf.Lerp(i==0 ? -12 : -3-i,-2-i*2,approach));
            }
            Thumb(Mathf.Lerp(27,Mathf.Lerp(36+10*spread,30,toSide)-11*open,approach),-5,10*approach*(1-open));
            // The focus dial sits directly above the lens key. Pinch its
            // lower rim with the thumb, keeping the deeper latch grip.
            var rim = new Vector3(-.040f,.064f,Mathf.Lerp(.079f,.091f,spread));
            var rail = new Vector3(-.036f,.069f,.072f);
            var offset = Vector3.Lerp(IndexPad(),Vector3.Lerp(rim,rail,toSide),approach);
            Seat(frame,center,offset,plane.forward,plane.forward,approach);
        }

        // The selector has a raised blade. Seat the pinch on the blade's
        // moving centreline and turn with its spindle, including the return.
        public void Selector(Transform eye, Transform blade, float reach, float grip)
        {
            float close = Mathf.SmoothStep(0, 1, grip);
            for (int i=0;i<4;i++)
            {
                var wrap = GripBends(i, i < 2 ? 72 + i*3 : 79 + i*3);
                SetFinger(i, Vector3.Lerp(relaxed[i], wrap, close), Mathf.Lerp(-3-i*3, -3-i*2, close));
            }
            Thumb(Mathf.Lerp(17,44,close),-6,17*close);

            var shaft = blade.up;
            var press = blade.position + shaft*.062f - blade.forward*.019f;
            var delta = press-eye.position;
            // Keep the grip and spindle on the same camera ray in the terminal view.
            var centre = eye.position + delta * Mathf.Min(1, 1.04f/Mathf.Max(.001f,delta.magnitude));
            var dial = Quaternion.LookRotation(-shaft, blade.forward);
            var palm = Quaternion.LookRotation(new Vector3(-.50f,.20f,1),Vector3.up);
            var square = Quaternion.LookRotation(-shaft,eye.up);
            var aim = Quaternion.FromToRotation(dial * palm * Vector3.forward,
                Vector3.Slerp(dial * palm * Vector3.forward,square * palm * Vector3.forward,.55f)) * dial * palm;
            var seated = aim * Quaternion.AngleAxis(133,Vector3.forward) * inversePalm;
            var rest = eye.rotation * Quaternion.LookRotation(new Vector3(-.37f,.43f,1), Vector3.up)
                * Quaternion.AngleAxis(68,Vector3.forward) * inversePalm;
            var frame = Quaternion.Slerp(rest, seated, reach);
            var thumb = socket.InverseTransformDirection(fingers[14].position - wrist.position);
            var pinch = Vector3.Lerp(IndexPad(),thumb,.47f);
            var low = eye.TransformPoint(.30f,-.72f,.42f);
            var contact = Vector3.Lerp(low,centre + shaft*(.085f*(1-close)),reach);
            var end = contact - frame * pinch;
            var lower = FollowPalm(frame * palmAxis, (end-eye.TransformPoint(.24f,-.55f,.10f)).normalized);
            var joint = end - lower*foreLength;
            var upperDir = Vector3.RotateTowards(lower,(joint-eye.TransformPoint(.28f,-.31f,0)).normalized,2.08f,0);
            SeatArm(frame,end,lower,upperDir);
        }

        internal void PanelGrip(Transform eye, Transform part, Vector3 at, bool dial, float reach, float grip)
        {
            if (dial)
            {
                TurnDial(eye,part,reach,grip);
                return;
            }
            float close = Mathf.SmoothStep(0,1,grip);
            for (int i=0; i<4; ++i)
            {
                float wrap = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.04f*(3-i),1,grip));
                var curled = GripBends(i,83 + i*3);
                SetFinger(i, Vector3.Lerp(relaxed[i],curled,wrap),Mathf.Lerp(-2-i*3,-3-i*2,wrap));
            }
            Thumb(Mathf.Lerp(12,50,close),-8,14*close);
            var mount = part.parent ? part.parent : part;
            var press = -mount.up*.68f - mount.forward*.77f + part.right*1.12f - part.forward*.74f;
            var seated = Quaternion.LookRotation(press,part.right) * inversePalm;
            var centre = new Vector3(-.024f,-.003f,.111f);
            var rest = eye.rotation * Quaternion.LookRotation(new Vector3(-.39f,.46f,1),Vector3.up)
                * Quaternion.AngleAxis(68,Vector3.forward) * inversePalm;
            var frame = Quaternion.Slerp(rest,seated,reach);
            var delta = at-eye.position;
            var near = eye.position + Vector3.ClampMagnitude(delta,1.04f);
            var low = eye.TransformPoint(.31f,-.68f,.32f);
            var contact = Vector3.Lerp(low,near-delta.normalized*(.10f*(1-close)),reach);
            var end = contact - frame * (Quaternion.Inverse(inversePalm) * centre);
            var lower = FollowPalm(frame * palmAxis, (end-eye.TransformPoint(.24f,-.55f,.10f)).normalized);
            var joint = end - lower*foreLength;
            var upperDir = Vector3.RotateTowards(lower,(joint-eye.TransformPoint(.28f,-.31f,0)).normalized,2.08f,0);
            SeatArm(frame,end,lower,upperDir);
        }

        // Keep the grip in spindle space as the camera moves.
        void TurnDial(Transform eye, Transform part, float reach, float grip)
        {
            float close = Mathf.SmoothStep(0,1,grip);
            float turn = Mathf.DeltaAngle(0, part.localEulerAngles.y);
            // Spread the fingers around the crown, opposing the thumb on the blade.
            for (int i=0; i<4; ++i)
            {
                var bent = i switch
                {
                    0 => new Vector3(-1.38f,22.09f,13f),
                    1 => new Vector3(-1.08f,1.39f,25.34f),
                    2 => new Vector3(-4.93f,-1.49f,26.64f),
                    _ => new Vector3(8.6f,12.94f,10.68f)
                };
                float spread = i switch { 0=>-7.88f, 1=>-7.34f, 2=>-6.27f, _=>7.68f };
                var open = relaxed[i] - new Vector3(16-3*i, 12-2*i, 0);
                float wrap = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.055f*(3-i),.90f+.03f*i,grip));
                SetFinger(i,Vector3.Lerp(open,bent,wrap),Mathf.Lerp(-7+3*i,spread,wrap),fitted:true);
            }
            Thumb(Mathf.Lerp(-35,-25.79f,close),Mathf.Lerp(-18,21.85f,close),4*close);
            fingers[12].rotation=Quaternion.AngleAxis(30.12f*reach,socket.right)*fingers[12].rotation;

            var localGrip = Quaternion.LookRotation(new Vector3(.31850f,-.43509f,.84217f),new Vector3(-.9475f,-.17264f,.26914f));
            var neutral = part.rotation * Quaternion.AngleAxis(-turn,Vector3.up) * localGrip;
            var offset = new Vector3(.02368f,.15522f,-.03547f);
            var seated = part.rotation * localGrip;
            // Lift clear of the end before closing the last few centimetres.
            float align = Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.92f,reach));
            var frame = Quaternion.Slerp(neutral,seated,align);
            var centre = part.position;
            var end = centre + part.rotation * offset;
            var low = eye.TransformPoint(.31f,-.68f,.32f);
            var brace = (-part.up-eye.right*.26f+eye.up*1.47f).normalized;
            var anchor = centre + part.up*.155f + eye.right*.023f - brace*foreLength;
            // Aim the sleeve from the seated pose. The lowered hand can pass
            // behind the elbow, so it cannot serve as an elbow direction target.
            var lower = Vector3.RotateTowards(frame*palmAxis,Vector3.Slerp(brace,(end-anchor).normalized,align),.64f,0);
            var joint = end - lower*foreLength;
            var upperDir = Vector3.RotateTowards(lower,(joint-eye.TransformPoint(.28f,-.31f,0)).normalized,2.08f,0);
            end = Vector3.Lerp(low,end,align) + part.up*(.12f*align*(1-close) + .12f*(align-reach));
            SeatArm(frame,end,lower,upperDir,turn*.95f*align);
        }

        // Keep the pad on the surface as the arm swings into view.
        // A camera close to a panel can be inside a normal elbow arc.
        internal void Operate(Transform eye, Vector3 contact, Vector3 inward, float reach, float grip,
            float turn, bool button, bool crossbar)
        {
            float grasp = Mathf.SmoothStep(0, 1, grip);
            for (int i=0; i<4; ++i)
            {
                float close = Mathf.SmoothStep(0,1,(grip-.04f*i)/.88f);
                var open = relaxed[i] + runningBend[i] * (.37f + i*.055f);
                var bent = GripBends(i, (crossbar ? 73 : 65) + i*2);
                if (button)
                {
                    if (i==0) open = bent = new Vector3(-12,-31,-14);
                    else open = bent = GripBends(i, 70 + i*5);
                }
                SetFinger(i, Vector3.Lerp(open,bent,close), button && i == 0 ? -12 : Mathf.Lerp(runningSpread[i],-1-i*2,close));
            }
            Thumb(button ? 27 : Mathf.Lerp(14,crossbar ? 38 : 32,grasp), button ? -12 : -4,button ? 0 : 12*grasp);

            var offset = button ? IndexPad()
                : new Vector3(-.038f, .064f, crossbar ? .084f : .09f);
            Vector3 at = eye.InverseTransformDirection(contact - eye.position);
            Vector3 normal = eye.InverseTransformDirection(inward).normalized;
            // Loose controls have a longer interaction ray than the arm.
            // Cap the reach along that ray without stretching either bone.
            float maxDepth = upperLength + foreLength + .075f;
            float length = at.magnitude;
            if (length > maxDepth)
                at *= (maxDepth + .055f*(1 - Mathf.Exp((maxDepth-length)/.055f))) / length;

            float closeUp = 1f - Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,.51f,at.z));
            var aim = Vector3.Slerp(new Vector3(-.48f,.55f,.90f).normalized,
                new Vector3(-.64f,.62f,.45f).normalized, closeUp);
            // Approach steep faces more squarely so the knuckles clear the lip.
            var palm = Vector3.RotateTowards(normal, aim, .89f+.27f*closeUp, 0);
            palm = Vector3.Slerp(aim, palm, reach);
            float roll = button ? 78 : crossbar ? 103 : 87;
            var frame = Quaternion.LookRotation(palm, Vector3.up) *
                Quaternion.AngleAxis(Mathf.Lerp(54, roll + turn, reach), Vector3.forward) * inversePalm;

            var poised = new Vector3(.012f,-.022f,-.014f);
            var rest = poised - normal * (.035f + Vector3.Dot(normal, poised));
            var pad = at + rest * (1 - grasp);
            var low = new Vector3(.28f,-.50f,Mathf.Min(.32f, at.z));
            var path = Vector3.Lerp(low, pad, reach);
            float arc = 4 * reach * (1 - reach);
            path += new Vector3(.038f,0,-.045f) * arc;
            // Stay on the player's side of the cap, including the return stroke.
            path -= normal * Mathf.Max(0, Vector3.Dot(path-at,normal) + .012f*arc);

            var end = path - frame * offset;
            var elbowAim = (end - new Vector3(.27f,-.37f,-.13f)).normalized;
            var lower = FollowPalm(palm, elbowAim);
            var joint = end - lower * foreLength;
            var shoulder = new Vector3(.24f,-.24f,-.14f);
            var upperDir = Vector3.RotateTowards(lower,(joint-shoulder).normalized,2.14f,0);
            SeatArm(eye.rotation * frame, eye.position + eye.rotation * end,
                eye.rotation * lower, eye.rotation * upperDir);
        }

        internal void WorkGrip(Transform plane, Vector3 centre, float turn, bool pump, float reach, float close, bool anchorToHandle)
        {
            var axis = plane.rotation * Quaternion.AngleAxis(turn,Vector3.forward);
            // Rotate the palm toward the rack while lifting a crosswise fuse.
            float crosswise=Mathf.InverseLerp(30,90,turn*side);
            var grip = pump ? Quaternion.Euler(0,Mathf.Lerp(22,42,crosswise)*side,0) :
                Quaternion.LookRotation(new Vector3(0,1,.62f),new Vector3(-side,.08f,.18f));
            if (anchorToHandle)
                grip = pump ? Quaternion.Euler(0,18,0) :
                    Quaternion.LookRotation(new Vector3(0,1,.23f),Vector3.left*side);
            var ready = Quaternion.LookRotation(new Vector3(-side*.28f,.55f,1), Vector3.up);
            var frame = axis * Quaternion.Slerp(ready,grip,reach);
            var offset = new Vector3(-.041f*side,.063f,pump ? .073f : .086f);
            if (anchorToHandle)
                offset = new Vector3(-.036f*side,.063f,pump ? .080f : .082f);
            var travel = new Vector3(side*.31f,-.81f,-.54f)*(1-reach);
            travel.z -= .085f*Mathf.Sin(Mathf.PI*reach) + .027f*(1-close);
            Seat(frame,centre + plane.TransformDirection(travel),offset,
                plane.TransformDirection(-side*.22f,1,.89f),plane.TransformDirection(-side*.18f,1,.38f),1,anchorToHandle && !pump);
            for(int i=0;i<4;i++)
            {
                float curl=Mathf.SmoothStep(0,1,(close-i*.038f)/.88f);
                var open=relaxed[i]+runningBend[i]*(.62f+.08f*i);
                // Curl the pads around the narrow pump sleeve and fuse barrels.
                var hook = GripBends(i,71+i*2);
                if (pump && anchorToHandle) hook = GripBends(i,88+i*2) + new Vector3(-4,1,8);
                else if (pump)
                {
                    // Leave room for the cylinder between the knuckles and
                    // pads. The shorter outside fingers wrap less at the base.
                    hook = i switch
                    {
                        0 => new Vector3(6,14,31),
                        1 => new Vector3(15,16,55),
                        2 => new Vector3(14,14,55),
                        _ => new Vector3(12,6,26)
                    };
                }
                SetFinger(i,Vector3.Lerp(open,hook,curl),pump ? -2-i*3 : -1-i*2);
            }
            float lockThumb = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,1,close));
            Thumb(Mathf.Lerp(12,anchorToHandle ? 47 : 39,lockThumb),-6,(pump ? 17 : 11)*lockThumb);
        }

        Quaternion PointFrame(Transform plane, float roll, float press, float ease)
        {
            var aim = plane.TransformDirection(-.35f,.34f+.16f*ease,1);
            float tilt = Mathf.Lerp(69,81,Mathf.InverseLerp(22,72,roll)) + press*3 - 10*ease;
            return Quaternion.LookRotation(aim,plane.up) *
                Quaternion.AngleAxis(tilt,Vector3.forward)*inversePalm;
        }

        internal void Touch(Transform plane, Vector3 point, float press, float roll, float ease, bool anchored = false)
        {
            var frame = PointFrame(plane,roll,press,ease);
            Reach(frame,point,Vector3.zero,plane.TransformDirection(-.42f,.76f,1),
                plane.TransformDirection(-.14f,.68f,1),0,press,0,ease,anchored ? 1 : 0);
        }

        internal void Transfer(Transform plane, Vector3 contact, Quaternion grip, Vector3 palm,
            float transition, float close, float pinch, Vector3 forearm, float lift)
        {
            var point = PointFrame(plane,47,1-lift,lift);
            var frame=Quaternion.Slerp(point,grip,transition);
            Reach(frame,contact,palm,Vector3.Lerp(plane.TransformDirection(-.38f,.54f,1),forearm,transition),
                plane.TransformDirection(-.18f,.65f,1),close,1-lift,pinch,lift,pinch > 0 ? 1 : transition);
        }

        // Release the thumb and first finger ahead of the others.
        void GraspStone(StoneGrip hold, float amount)
        {
            float pinch = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.1f, 1, amount));
            Finger(0, Mathf.Lerp(-3, hold.Curl.x, pinch), Mathf.Lerp(-8, 2, pinch));
            Finger(1, Mathf.Lerp(1, hold.Curl.y, amount), Mathf.Lerp(-10, 1, amount));
            Finger(2, Mathf.Lerp(5, hold.Curl.z, amount), Mathf.Lerp(-12, -.6f, amount));
            Finger(3, Mathf.Lerp(10, hold.Curl.w, amount), Mathf.Lerp(-15, -2, amount));
            Thumb(Mathf.Lerp(19, hold.Thumb.x, pinch), hold.Thumb.y * pinch);
        }

        public void Tap(Transform grip, float support, float turn, float press)
        {
            if (!grip || support <= 0) return;
            // Settle the pad over the key as the fingers wrap around the rail.
            // The thumb points across the handset, so tip it around the long
            // edge of the bezel to press into the face.
            float seated = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, .98f, support));
            bool useLeft = side < 0;
            float amount = Mathf.Abs(turn);
            float tilt = useLeft
                ? 15f * seated + 1.2f * Mathf.Sin(Mathf.PI * amount) - 3.50f * amount - 3.19f * press
                : -11f * seated - 1.5f * Mathf.Sin(Mathf.PI * amount) + 3.23f * amount + 2.85f * press;
            var flex = Quaternion.AngleAxis(tilt, grip.up);
            // On the left, the thumb rests between the list (+) and back (-)
            // keys. The right thumb rests just above the orange confirm key.
            var basePose = fingers[12].rotation;
            var midPose = fingers[13].rotation;
            var padPose = fingers[14].rotation;
            Quaternion Sweep(float degrees) => Quaternion.AngleAxis(degrees, grip.forward) * flex;
            float back = Mathf.Max(0,-turn);
            fingers[12].rotation = Sweep(useLeft ? 3*(turn-seated) : 5*turn) * basePose;
            fingers[13].rotation = Sweep(useLeft ? 14*(turn-seated) : 21*turn) * midPose;
            fingers[14].rotation = Sweep(useLeft ? 16*(turn-seated)-back : 27*turn) * padPose;
        }

        public void Hold(Transform root, Transform grip, float reach)
        {
            if (!grip || reach <= 0f) return;
            var outward = root.right * side;
            float weight = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .9f, reach));
            // Let the open palm approach the outside edge before the fingers close.
            Vector3 start = wrist.position;
            Vector3 target = Vector3.Lerp(start, grip.position, weight) +
                (side > 0 ? outward * .19f + root.up * .10f : outward * .09f) * Mathf.Sin(Mathf.PI * reach);
            Vector3 span = target - upper.position;
            float reachLimit = upperLength + foreLength - .009f;
            var axis = span.normalized;
            float distance = Mathf.Clamp(span.magnitude, Mathf.Abs(upperLength - foreLength) + .01f, reachLimit);
            // The collar can roll slightly forward at full extension.
            if (span.magnitude > reachLimit)
                upper.position += axis * Mathf.Min(.065f, span.magnitude - reachLimit);
            float mid = (upperLength * upperLength - foreLength * foreLength + distance * distance) / (2 * distance);
            Vector3 aim = grip.rotation * armAxis;
            var natural = target - aim * foreLength - upper.position;
            var pole = Vector3.ProjectOnPlane(natural + outward * .084f - root.up * .062f, axis).normalized;
            if (pole.sqrMagnitude < .01f) pole = Vector3.ProjectOnPlane(outward, axis).normalized;
            Vector3 bend = axis * mid + pole * Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - mid * mid));
            // Keep the palm on its rail through the belt-to-reading turn.
            // Bring the elbow under the load before the wrist can fold back.
            var hand = Quaternion.Slerp(wrist.rotation, grip.rotation*handInGrip, weight);
            var palm = hand * Quaternion.Inverse(handInGrip) * palmAxis;
            Vector3 forearm = (target - upper.position - bend).normalized;
            var lower = FollowPalm(palm,forearm);
            var joint = target - lower * foreLength;
            var corrected = (joint-upper.position).normalized*upperLength;
            upper.position = joint-corrected;
            Pose(grip, target, corrected, reach, weight);
            // Close around the back of the receiver before the thumb
            // takes the front keys. Keep the thumb calibration used by Tap.
            for (int i = 0; i < 4; i++)
            {
                float startCurl = .45f + .038f*(3-i);
                float curl = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(startCurl, 1f, reach));
                SetFinger(i, GripBends(i, 28 + 3*i), -2-i*3, curl);
            }
            float thumb = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.61f, 1f, reach));
            for (int i = 12; i < fingers.Length; i++)
                fingers[i].localRotation = Quaternion.Slerp(fingers[i].localRotation, closed[i], thumb);
        }

        public void DrawFromPocket(Transform pocket, Transform grip, float reach, float curl, Transform stone, float freeTurn, StoneGrip hold)
        {
            // Approach around the outside of the flap. Turn the whole forearm
            // with the specimen as it goes from edge-on to flat.
            var target = Vector3.Lerp(wrist.position, grip.position, reach)
                + (pocket.right * .231f - pocket.forward * (.084f * (1 - reach))) * Mathf.Sin(Mathf.PI * reach);
            var orientation = Quaternion.Slerp(wrist.rotation * Quaternion.Inverse(handInGrip), grip.rotation, reach);
            var aim = orientation * palmAxis;
            var span = target - upper.position;
            float d = Mathf.Clamp(span.magnitude, Mathf.Abs(upperLength - foreLength) + .01f,
                upperLength + foreLength - .006f);
            var axis = span.normalized;
            upper.position += (span.magnitude - d) * axis;
            span = axis * d;
            float mid = (upperLength * upperLength - foreLength * foreLength + d * d) / (2 * d);
            // A continuous outside elbow pole avoids flipping the elbow over
            // the shoulder when the hand passes from the hip to the tray.
            var outward = pocket.right + pocket.up * .32f - pocket.forward * .04f;
            var pole = Vector3.ProjectOnPlane(outward, axis).normalized;
            var ideal = Vector3.ProjectOnPlane(-aim, axis).normalized;
            float swivel = 12 * Mathf.SmoothStep(0, 1, Vector3.Dot(ideal, pole) * 2);
            pole = Vector3.RotateTowards(pole, ideal, swivel * Mathf.Deg2Rad, 0);
            var bend = axis * mid + pole * Mathf.Sqrt(Mathf.Max(0, upperLength * upperLength - mid * mid));
            var fore = (span - bend).normalized;
            // Share the turn between the load and the collar. At the two
            // fixed endpoints only the collar can give to protect the wrist.
            var aligned = Vector3.RotateTowards(fore, aim, 16 * Mathf.Deg2Rad, 0);
            var rotation = Quaternion.FromToRotation(aim, aligned);
            rotation = Quaternion.Slerp(Quaternion.identity, rotation, freeTurn);
            if (stone)
            {
                stone.SetPositionAndRotation(target + rotation * (stone.position - target), rotation * stone.rotation);
            }
            var natural = Vector3.RotateTowards(rotation * aim, fore, 17 * Mathf.Deg2Rad, 0);
            var joint = target - natural * foreLength;
            // Let the shoulder come forward when the pocket is tight to the chest.
            bend = Vector3.RotateTowards(natural, (joint - upper.position).normalized, 2.08f, 0) * upperLength;
            upper.position = joint - bend;
            orientation = rotation * orientation;
            grip.SetPositionAndRotation(target, orientation);
            Pose(grip, target, bend, 1, 1);
            GraspStone(hold, curl * reach);
        }

        // In the close-up view, the load fixes the hand pose. Follow its long
        // axis back to the elbow so a quarter turn comes from the whole arm.
        public Vector3 PalmAxis => palmAxis;

        public void Carry(Transform bench, Transform suit, Transform grip, float curl, StoneGrip hold)
        {
            Vector3 palm = Vector3.ProjectOnPlane(grip.rotation * palmAxis, bench.up).normalized;
            Vector3 direction = (Vector3.Slerp(palm, bench.forward, .11f) - bench.up * .10f).normalized;
            // The grip marker's parent is on the suit belt. Preserve the
            // world-space target when moving the shoulder into reach.
            Vector3 target = grip.position;
            Vector3 joint = target - direction * foreLength;
            Vector3 shoulder = bench.TransformPoint(.49f, 1.37f, -1.03f);
            Vector3 bend = Vector3.RotateTowards(direction, (joint - shoulder).normalized, 2.08f, 0) * upperLength;
            suit.position += joint - bend - upper.position;
            grip.position = target;
            Pose(grip, target, bend, 1, 1);
            // Keep the fingers together on approach. Wrap the pads around
            // the stone in succession, with the outer two loosely supporting it.
            for (int i=0;i<4;i++)
            {
                float close=Mathf.SmoothStep(0f,1f,(curl-i*.05f)/.85f);
                float load=hold.Curl[i];
                var open=relaxed[i]+new Vector3(2+i,2+i,i==0 ? 15 : 8);
                var held=relaxed[i]+new Vector3(9+load*.12f,11+load*.32f,(i==0 ? 29 : 13)+load*.22f);
                SetFinger(i,Vector3.Lerp(open,held,close),Mathf.Lerp(-2-3*i,2-5*i,close));
            }
            Thumb(Mathf.Lerp(32,24+hold.Thumb.x*.5f,curl),Mathf.Lerp(-10,hold.Thumb.y*.45f,curl));
        }

        void Pose(Transform grip, Vector3 target, Vector3 bend, float reach, float weight)
        {
            Quaternion hand = Quaternion.Slerp(wrist.rotation, grip.rotation * handInGrip, weight);
            Quaternion fore = Quaternion.Slerp(elbow.rotation, grip.rotation * foreInGrip, weight);
            var original = elbow.rotation;
            Vector3 foreDirection = Quaternion.Inverse(original) * (wrist.position - elbow.position);
            var upperTarget = Quaternion.FromToRotation(elbow.position - upper.position, bend) * upper.rotation;
            upper.rotation = Quaternion.Slerp(upper.rotation, upperTarget, Mathf.Min(1, reach * 3));
            var foreTarget = Quaternion.FromToRotation(fore * foreDirection, target - elbow.position) * fore;
            elbow.rotation = Quaternion.Slerp(elbow.rotation, foreTarget, Mathf.Min(1, reach * 3));
            wrist.rotation = hand;
        }
    }

    private Arm leftArm, rightArm;

    internal Quaternion SampleRoll(StoneGrip grip, float degrees)
    {
        if (!suit) Equip();
        return Quaternion.AngleAxis(degrees, grip.Palm * rightArm.PalmAxis);
    }

    // The full walking rig is hidden at consoles and in zero gravity.
    // Reuse its bind pose and textures for close work at the equipment.
    internal sealed class EquipmentReach
    {
        readonly Transform rig;
        readonly Arm arm, support;
        readonly System.Collections.Generic.List<Renderer> left=new(), right=new();
        internal EquipmentReach(Transform rack, bool paired=false, bool worldSize=false)
        {
            rig=Instantiate(Resources.Load<GameObject>(RigPath),rack,false).transform;
            rig.name="Equipment reach";
            if (worldSize) rig.localScale /= Mathf.Max(.01f,rack.lossyScale.x);
            var animator=rig.GetComponentInChildren<Animator>(true);
            if(animator) animator.enabled=false;
            foreach(var clip in Resources.LoadAll<AnimationClip>(RigPath))
                if(clip.name=="Astronaut|grasp") clip.SampleAnimation(rig.gameObject,clip.length);
            var cloth=Fabric("FieldReceiver-Workwear");
            var sleeves=Fabric("BodyCloth");
            foreach(var part in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                bool upper=part.name.EndsWith(" upper sleeve");
                part.enabled=(part.name.StartsWith("Right ") || (paired && part.name.StartsWith("Left ")))
                    && (upper || part.sharedMaterial.name.StartsWith("FieldReceiver"));
                if(!part.enabled)continue;
                if(part.name.StartsWith("Left "))left.Add(part); else right.Add(part);
                part.updateWhenOffscreen=true;
                part.SetPropertyBlock(upper?sleeves:cloth);
            }
            arm=new Arm(rig.Find("Astronaut/hips/spine/spine1/chest"),"R",1);
            if(paired)support=new Arm(rig.Find("Astronaut/hips/spine/spine1/chest"),"L",-1);
            Hide();
        }
        internal void Hide(){ if(rig)rig.gameObject.SetActive(false); }
        internal void WorkGrip(Transform plane,Vector3 centre,float turn,bool pump,bool port,float reach,float close,bool anchorToHandle=false)
        {
            rig.gameObject.SetActive(true);
            foreach(var part in left)part.enabled=port;
            foreach(var part in right)part.enabled=!port;
            (port ? support : arm).WorkGrip(plane,centre,turn,pump,reach,close,anchorToHandle);
        }

        internal void Selector(Transform eye,Transform blade,float reach,float grip)
        {
            rig.gameObject.SetActive(true);
            arm.Selector(eye,blade,reach,grip);
        }

        internal void PanelGrip(Transform eye,Transform part,Vector3 at,bool dial,float reach,float grip)
        {
            rig.gameObject.SetActive(true);
            arm.PanelGrip(eye,part,at,dial,reach,grip);
        }

        internal void Operate(Transform eye,Vector3 point,Vector3 inward,float reach,float grip,float degrees,bool button,bool bar)
        {
            rig.gameObject.SetActive(true);
            arm.Operate(eye,point,inward,reach,grip,degrees,button,bar);
        }

        internal void Point(Transform face,Vector3 tip,float press,float roll,float lift,bool anchored=false)
        {
            rig.gameObject.SetActive(true);
            foreach(var part in left)part.enabled=false;
            foreach(var part in right)part.enabled=true;
            arm.Touch(face,tip,press,roll,lift,anchored);
        }

        internal void PoseAt(Transform rail,Transform module,Vector3 point,float transfer,float close,float lift)
        {
            rig.gameObject.SetActive(true);
            var frame=module.rotation*Arm.CartridgeRotation;
            arm.Transfer(rail,rail.TransformPoint(point),frame,new Vector3(-.036f,.069f,.072f),
                transfer,close,0,module.TransformDirection(-.33f,.46f,1),lift);
        }

        internal void Handle(Transform load,float close,float lift)
        {
            rig.gameObject.SetActive(true);
            foreach(var part in left)part.enabled=true;
            float arc=Mathf.Sin(lift*Mathf.PI);
            var frame=load.rotation*Quaternion.LookRotation(new Vector3(.05f,.35f-.16f*lift,1),Vector3.left)
                *Quaternion.Euler(19*lift,0,13*(1-lift));
            var point=load.TransformPoint(-.025f,-.14f,-.201f);
            // Unhook downwards before drawing the fingers past the bar.
            point-=load.up*(.048f*(1-close));
            point+=load.TransformDirection(-.17f,-.41f,-.18f)*(1-lift)
                +load.TransformDirection(-.022f,-.01f,-.041f)*arc;
            support.Reach(frame,point,new Vector3(.039f,.059f,.08f),
                load.TransformDirection(.55f,.43f,1),load.TransformDirection(.45f,.65f,1),
                close,0,0,1-lift,1);
        }

        internal void Pinch(Transform eye,Quaternion face,Vector3 edge,float turn,float close,float lift)
        {
            rig.gameObject.SetActive(true);
            // The disk rotates inside the arm, never inside the grip.
            var frame=face*Quaternion.Euler(-8,-20,0);
            edge -= face * Vector3.right * (.009f * close);
            arm.Transfer(eye,edge,frame,Vector3.zero,turn,close,1,
                eye.TransformDirection(-.38f,.52f,1),lift);
        }

        internal void TurnControl(Transform plane,Vector3 center,float angle,float narrow,
            float approach,float roll,Transform module=null,float toSide=0)
        {
            rig.gameObject.SetActive(true);
            if(!module)foreach(var part in left)part.enabled=false;
            arm.TurnGrip(plane,plane.TransformPoint(center),angle,narrow,approach,toSide,
                module?module.rotation:plane.rotation,roll);
        }
    }
    private Transform leftGrip, rightGrip;
    private Vector2 armSwing;
    private float carry, brace, draw, leftTurn, rightTurn, keyTravel, sprintBlend;
    private Transform receiverMount, latch, leftCradle, rightCradle;
    private int gripFrame = -1;
    private Transform spine, chest;
    private Vector3 leftShoulderRest, rightShoulderRest;
    private Transform leftShoulder, rightShoulder;

    internal void HoldReceiver(Transform primary, Transform support, float oneHand, float twoHands, float lift, float left, float right, float press)
    {
        leftGrip = primary;
        rightGrip = support;
        carry = oneHand;
        brace = twoHands;
        draw = lift;
        leftTurn = left;
        rightTurn = right;
        keyTravel = press;
        gripFrame = Time.frameCount;
    }

    private void FitArms(AnimationClip grasp)
    {
        grasp.SampleAnimation(suit.gameObject, grasp.length);
        pelvisRest = hips.localRotation;
        pelvisCentre = hips.localPosition.x;
        FitReceiverMount();
        spine = hips.Find("spine");
        chest = spine.Find("spine1/chest");
        leftShoulder = chest.Find("shoulder_L/upperarm_L");
        rightShoulder = chest.Find("shoulder_R/upperarm_R");
        leftShoulderRest = leftShoulder.localPosition;
        rightShoulderRest = rightShoulder.localPosition;
        leftArm = new Arm(chest, "L", -1);
        rightArm = new Arm(chest, "R", 1);
    }

    // The hips carry the frame. The live world-space canvas stays in its UI
    // hierarchy, so neither its scale nor the hand IK can feed back into the belt.
    private void FitReceiverMount()
    {
        var prefab = Resources.Load<GameObject>("SurveyKit/ReceiverMount");
        receiverMount = Instantiate(prefab, suit, false).transform;
        receiverMount.name = "ReceiverMount";
        // Balance the two belt items across the hips so the arms can swing
        // past them without the right elbow flaring out around the pocket.
        receiverMount.localPosition = new Vector3(-.156f, 1.023f, .213f);
        receiverMount.localRotation = Quaternion.identity;
        receiverMount.SetParent(hips, true);
        foreach (var part in receiverMount.GetComponentsInChildren<Renderer>(true))
            part.gameObject.layer = gameObject.layer;
        latch = receiverMount.Find("Spring latch");
        leftCradle = receiverMount.Find("Lower cradle L");
        rightCradle = receiverMount.Find("Lower cradle R");
    }

    private void MoveCatch(float lift)
    {
        // Open before the case moves. Once clear, fold the three arms
        // back toward the empty frame. Reversing mid-draw retraces the path.
        float open = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.195f, .34f, lift));
        float fold = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.61f, .85f, lift));
        latch.localRotation = Quaternion.AngleAxis(Mathf.Lerp(-22 * open, 38, fold), Vector3.right);
        leftCradle.localRotation = rightCradle.localRotation =
            Quaternion.AngleAxis(Mathf.Lerp(21 * open, -27, fold), Vector3.right);
    }

    private void DockReceiver()
    {
        var housing = leftGrip.parent.parent;
        // Pull straight past the hooks before tipping the CRT up for reading.
        float slide = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.32f, .74f, draw));
        float tilt = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.59f, 1f, draw));
        var clear = receiverMount.position + receiverMount.forward * (.215f * slide);
        housing.SetPositionAndRotation(Vector3.Lerp(clear, housing.position, tilt),
            Quaternion.Slerp(receiverMount.rotation, housing.rotation, tilt));
        housing.localScale = Vector3.Lerp(Vector3.one / 3200f, housing.localScale, tilt);
    }

    private void FollowReceiver()
    {
        // Don't let a prior reach change the following frame's bone lengths.
        leftShoulder.localPosition = leftShoulderRest;
        rightShoulder.localPosition = rightShoulderRest;
        // Interpolate the footfall phase between physics samples so the
        // wrist does not pause for a frame on high refresh displays.
        float tick = Mathf.Clamp((float)(Time.timeAsDouble - Time.fixedTimeAsDouble), 0, Time.fixedDeltaTime);
        float cycle = phase * Mathf.PI * 2 + .16f +
            (tick - .5f * Time.fixedDeltaTime) * (Mathf.PI / Mathf.Lerp(.365f, .285f, sprintBlend)) * walking;
        // Sidestepping at speed still needs a counter-swing even when
        // the forward component of the stride drops to zero.
        float sideStep = sprintBlend * Mathf.Abs(travel.x);
        float swing = Mathf.Lerp(travel.z, .65f, sideStep * sideStep);
        Vector2 beat = new Vector2(Mathf.Cos(cycle), Mathf.Sin(cycle)) * (walking * swing);
        armSwing = Vector2.Lerp(armSwing, beat, 1 - Mathf.Exp(-Time.deltaTime * 24));
        float free = gripFrame == Time.frameCount ? 1 - brace : 1;
        float lean = sprintBlend * Mathf.Clamp01(travel.z) * free;
        if (!Unloading && walking > 0)
        {
            float pitch = 10 * lean + 3 * walking * (1 - sprintBlend) * free * Mathf.Clamp01(travel.z);
            spine.rotation = Quaternion.AngleAxis(pitch, transform.right) *
                Quaternion.AngleAxis(-4 * armSwing.x * lean, transform.up) * spine.rotation;
        }
        leftArm.Swing(transform, armSwing, walking, sprintBlend);
        rightArm.Swing(transform, armSwing, walking, sprintBlend);
        MoveCatch(gripFrame == Time.frameCount && leftGrip ? draw : 1f);
        if (gripFrame != Time.frameCount) return;
        // Share the reach with the upper body. Keep the soles planted and
        // let the collar follow the glance instead of locking the elbows.
        float reading = Mathf.SmoothStep(0, 1, draw);
        spine.rotation = Quaternion.AngleAxis(8 * reading, transform.right) * spine.rotation;
        chest.rotation = Quaternion.AngleAxis(3 * reading, transform.right) * chest.rotation;
        if (leftGrip && draw < 1) DockReceiver();
        leftArm.Hold(transform, leftGrip, carry);
        if (!Unloading) rightArm.Hold(transform, rightGrip, brace);
        leftArm.Tap(leftGrip, carry, leftTurn, leftTurn != 0 ? keyTravel : 0);
        if (!Unloading) rightArm.Tap(rightGrip, brace, rightTurn, rightTurn != 0 ? keyTravel : 0);
    }
}
