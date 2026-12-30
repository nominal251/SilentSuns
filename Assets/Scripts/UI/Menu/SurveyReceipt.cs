using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace SilentSuns.Menu
{
    // Preserve each completed system before the ship clears its instruments.
    public sealed class SurveyReceipt : MonoBehaviour
    {
        public sealed class Contact
        {
            public string Name, Atmosphere, Surface;
            public bool ImageFiled, WaveformFiled, CompositionFiled;
            public Vector3? RecordedWave;
            public string LocalName;
            public int SystemNumber;
            public bool AcidSprings, AirAnalyzed, TerrainAnalyzed;
            public int? WaterPH;

            // Stable across play sessions, list reordering and contacts in different systems.
            public int IllustrationSeed
            {
                get
                {
                    uint h = (uint)SystemNumber;
                    foreach (char c in Name) h = unchecked(h * 31 + c);
                    return (int)(h % 997);
                }
            }
            public Sprite Spectrogram;
            public AudioClip Signal;
        }

        private static readonly List<Contact> archive = new();
        internal static IReadOnlyList<Contact> FiledContacts => archive;
        private static bool filed;
        public static void Clear() { archive.Clear(); filed = false; }
        public static void Record(int number, IEnumerable<Contact> entries)
        {
            archive.RemoveAll(c => c.SystemNumber == number);
            foreach (var entry in entries)
            {
                entry.SystemNumber = number;
                archive.Add(entry);
            }
            filed = true;
        }

        private static readonly Color Ground = new Color32(9, 18, 35, 255);
        private static readonly Color Well = new Color32(5, 9, 50, 255);
        private static readonly Color Line = new Color32(103, 134, 197, 255);
        private static readonly Color Dim = new Color32(181, 209, 255, 255);
        private static readonly Color Ochre = new Color32(255, 212, 100, 255);
        private Transform page;
        private Transform surface;
        private TerminalButton returnKey, listenKey;
        private AudioSource receiver;
        private bool listening, records, composition;
        private int index;
        private MasterComputerDisplay display;
        private Camera eye;
        private float arrival, signOffTime;
        private const float GoodnightDuration = 1.45f;
        private TerminalMenuMusic music;
        private bool signingOff;
        private Material wake;
        private CanvasGroup choices;
        private Material sky, signalGlass;
        private RawImage flyby;
        private RectTransform cursor;
        private static readonly Color Paper = new Color32(255,245,217,255);
        private static readonly Color Ice = new Color32(96,222,244,255);
        private bool selectedDefault;
        private CanvasGroup endingInk;
        private TMP_Text farewell;

        private void Start()
        {
            if (!EventSystem.current) new GameObject("Archive input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = true;
            eye = Camera.main;
            music = display.GetComponentInChildren<TerminalMenuMusic>();
            if (music) music.Play();
            receiver = gameObject.AddComponent<AudioSource>();
            receiver.playOnAwake = false;
            receiver.volume = .30f;
            receiver.outputAudioMixerGroup = GameAudio.InterfaceGroup;
            surface = TerminalUI.Panel("Phosphor", transform, 0, 0, 1, 1, Ground).transform;
            wake = new Material(Resources.Load<Material>("TerminalWake"));
            wake.SetFloat("_Aspect", 16f / 9);
            wake.SetVector("_Origin", new Vector4(.5f, .56f, 0, 0));
            wake.SetFloat("_Approach", 1.15f);
            sky = new Material(Resources.Load<Shader>("ArcadiaSky"));
            arrival = Time.unscaledTime;
            Draw();
        }

        public void Attach(MasterComputerDisplay owner) => display = owner;

        private void LateUpdate()
        {
            if (eye && display)
            {
                var glass = display.Screen;
                float height = glass.bounds.size.y;
                float width = glass.bounds.size.x;
                float settle = GamePreferences.ReducedMotion ? 1 : Mathf.SmoothStep(0,1,(Time.unscaledTime-arrival)/.85f);
                float distance = Mathf.Max(height*.63f, width*.55f / eye.aspect) / Mathf.Tan(.5f * eye.fieldOfView * Mathf.Deg2Rad);
                var center = glass.bounds.center;
                var position = center + Vector3.forward * (distance + (1-settle)*.21f)
                    + Vector3.up * (.018f + (1-settle)*.045f) + Vector3.right * (.035f + (1-settle)*.05f);
                eye.transform.SetPositionAndRotation(position, Quaternion.LookRotation(center - position, Vector3.up));
            }
            sky.SetFloat("_Seconds", GamePreferences.ReducedMotion ? 5f : Time.unscaledTime - arrival);
            if (listening && cursor && receiver.clip)
            {
                float x = .01f + .974f * Mathf.Clamp01(receiver.time / receiver.clip.length);
                cursor.anchorMin = new Vector2(x, .025f);
                cursor.anchorMax = new Vector2(x + .004f, .975f);
            }
            if (filed && !records && endingInk) UpdateLight();
            // Both the CRT shutdown and the adjustable music fade must finish before scene unload.
            if (signingOff && (!filed || Time.unscaledTime - signOffTime >= GoodnightDuration)
                && (!music || !music.IsFading) && !TerminalTransition.IsActive)
                TerminalTransition.LoadScene("MainMenu");
            if (listening && !receiver.isPlaying) { listening = false; UpdateListenKey(); }
        }

        private static TMP_Text Ink(Transform parent, string value, float x, float y, float w, float h, int size, Color tint, bool right = false)
        {
            var label = TerminalUI.Text("Readout",parent,value,x,y,w,h,size);
            label.color = tint;
            label.richText = false;
            if (right) label.alignment = TextAlignmentOptions.MidlineRight;
            return label;
        }
        private static void Rule(Transform parent,float x,float y,float width) =>
            TerminalUI.Panel("Rule",parent,x,y,width,.0025f,Line).raycastTarget = false;

        // The terminal canvas is 1280 x 720. One logical pixel is two canvas units.
        private static void Stroke(Transform parent, float x, float y, float w, float h, Color ink)
        {
            TerminalUI.Panel("Pixel rule", parent, x, y, w, h, ink).raycastTarget = false;
        }

        private static void Bevel(Transform parent, float width, float height, bool inset = false)
        {
            Color lit = new Color32(139, 171, 234, 255);
            Color shade = new Color32(1, 3, 29, 255);
            float dx = 1 / (640 * width), dy = 1 / (360 * height);
            Stroke(parent, 0, 0, 1, dy, inset ? shade : lit);
            Stroke(parent, 0, 0, dx, 1, inset ? shade : lit);
            Stroke(parent, 0, 1-dy, 1, dy, inset ? lit : shade);
            Stroke(parent, 1-dx, 0, dx, 1, inset ? lit : shade);
        }

        private static TerminalButton Key(Transform parent,string text,float x,float y,float w,float h,UnityEngine.Events.UnityAction act)
        {
            var key = TerminalUI.Button(parent,text,x,y,w,h,act);
            var palette = key.colors;
            palette.normalColor = new Color32(20,39,127,255);
            palette.highlightedColor = palette.selectedColor = TerminalUI.Ink;
            palette.pressedColor = Ochre;
            palette.disabledColor = palette.normalColor;
            palette.fadeDuration = .035f;
            key.colors = palette;
            var caption = key.GetComponentInChildren<TMP_Text>();
            caption.alignment = TextAlignmentOptions.Center;
            caption.fontStyle |= FontStyles.Bold;
            Bevel(key.transform, w, h);
            key.targetGraphic.CrossFadeColor(palette.normalColor,0,true,true);
            return key;
        }

        private void Draw()
        {
            if (page) { page.gameObject.SetActive(false); Destroy(page.gameObject); }
            receiver.Stop();
            listening = false;
            listenKey = null;
            cursor = null;
            page = TerminalUI.Rect("Archive page", surface,0,0,1,1);
            selectedDefault = false;
            display.SetArchiveSpill(0);
            if (filed && !records)
            {
                ShowEnding();
                return;
            }
            if (!filed)
            {
                Ink(page, "Flight archive", .06f, .23f, .88f, .15f, 64, TerminalUI.Ink);
                Ink(page, "No survey was filed in this session.", .06f, .42f, .88f, .10f, 32, Dim);
                returnKey = Key(page, "Log off", .64f, .855f, .296f, .078f, LeaveArchive);
                EventSystem.current.SetSelectedGameObject(returnKey.gameObject);
                return;
            }

            var contact = archive[index];
            if (contact.ImageFiled) Sky(page, contact);
            TerminalUI.Panel("Archive title", page, .038f,.052f,.924f,.087f,TerminalUI.Ink);
            var navy = TerminalUI.Blue;
            // Magnetic disk glyph, set into the reverse video title strip.
            Stroke(page, .055f, .069f, .030f, .053f, navy);
            Stroke(page, .062f, .069f, .018f, .019f, TerminalUI.Ink);
            Stroke(page, .073f, .071f, .004f, .013f, navy);
            Stroke(page, .060f, .098f, .020f, .024f, TerminalUI.Ink);
            Stroke(page, .063f, .104f, .014f, .003f, navy);
            Stroke(page, .063f, .112f, .009f, .003f, navy);
            Ink(page, "SURVEY LOG", .102f, .052f, .42f, .087f, 39, navy).fontStyle |= FontStyles.Bold;
            Ink(page, $"ARCADIA   /   SYSTEM {contact.SystemNumber:00}", .50f, .052f, .444f, .087f, 27, navy, true).fontStyle |= FontStyles.Bold;
            Stroke(page, .038f, .149f, .924f, .004f, Line);
            Stroke(page, .038f, .153f, .0016f, .68f, Line);
            Stroke(page, .9604f, .153f, .0016f, .68f, Line);
            Stroke(page, .431f, .153f, .0016f, .68f, Line);
            Rule(page, .038f, .831f, .924f);
            string label = string.IsNullOrWhiteSpace(contact.LocalName) ? contact.Name : $"{contact.Name} / {contact.LocalName}";
            var nameplate = Ink(page, label, .043f, .716f, .383f, .065f, 31, Paper);
            Ink(page, contact.ImageFiled ? "ORBITAL MODEL" : "NO PHOTOGRAPH FILED", .05f, .776f, .37f, .04f, 19, Dim).alignment = TextAlignmentOptions.Center;
            nameplate.alignment = TextAlignmentOptions.Center;
            nameplate.enableAutoSizing = true;
            nameplate.fontSizeMin = 18;
            nameplate.textWrappingMode = TextWrappingModes.NoWrap;
            Ink(page, $"CONTACT  {index+1:00} / {archive.Count:00}", .457f, .181f, .47f, .056f, 26, Ochre);
            string source = contact.WaterPH.HasValue || contact.TerrainAnalyzed || contact.AirAnalyzed
                ? "ORBIT + SURFACE" : "ORBITAL SCAN";
            Ink(page, source, .68f, .181f, .258f, .056f, 21, Dim, true);
            Rule(page, .456f, .244f, .484f);

            if (composition)
            {
                Readings(contact.AirAnalyzed ? "ATMOSPHERE / FIELD TEST" : "ATMOSPHERE", contact.Atmosphere, .262f, Ice);
                Readings(contact.TerrainAnalyzed ? "SURFACE COMPOSITION / SAMPLE" : "SURFACE COMPOSITION", contact.Surface, .47f, Ochre);
                if (contact.WaterPH.HasValue)
                    Ink(page, $"Water sample: pH {contact.WaterPH.Value}", .719f, .706f, .226f, .078f, 24, Paper, true);
            }
            else
            {
                Ink(page, "SIGNAL RECORD", .46f, .259f, .475f, .063f, 30, Paper);
                var plate = TerminalUI.Panel("Spectrogram glass", page, .46f, .342f, .486f, .303f, Well).transform;
                if (contact.WaveformFiled && contact.Spectrogram)
                {
                    var image = TerminalUI.Rect("Recorded spectrogram", plate, .01f, .025f, .98f, .95f).gameObject.AddComponent<Image>();
                    image.sprite = contact.Spectrogram;
                    if (!signalGlass)
                    {
                        signalGlass = new Material(sky);
                        signalGlass.SetFloat("_Record", -2);
                    }
                    image.material = signalGlass;
                    // Fill the full horizontal time axis used by the playhead.
                    image.preserveAspect = false;
                    image.raycastTarget = false;
                }
                else Centre(plate, "No spectrogram on file", .33f, .34f, 24, Dim);
                Bevel(plate, .486f, .303f, true);
                if (contact.WaveformFiled && contact.Signal)
                {
                    if (contact.Spectrogram)
                    {
                        cursor = TerminalUI.Panel("Playback position", plate, 0, .025f, .004f, .95f, Paper).rectTransform;
                        cursor.gameObject.SetActive(false);
                    }
                    listenKey = Key(page, "Play recording", .723f, .706f, .223f, .078f, ToggleSignal);
                }
                else Ink(page, "No recording filed", .723f, .706f, .223f, .078f, 22, Dim, true);
            }

            var focus = Key(page, composition ? "View signal" : "View composition", .46f, .706f, .246f, .078f,
                () => { composition = !composition; Draw(); });
            Key(page, "Close log", .052f, .863f, .178f, .078f, () => { records = false; Draw(); });
            if (archive.Count > 1)
            {
                Key(page, "< Prev contact", .273f, .863f, .217f, .078f, () => Move(-1));
                Key(page, "Next contact >", .510f, .863f, .217f, .078f, () => Move(1));
            }
            returnKey = Key(page, "Log off", .770f, .863f, .178f, .078f, LeaveArchive);
            EventSystem.current.SetSelectedGameObject(focus.gameObject);
        }

        private void Readings(string title, string data, float top, Color tint)
        {
            Ink(page, title, .46f, top, .485f, .054f, 25, tint);
            if (!archive[index].CompositionFiled || string.IsNullOrWhiteSpace(data)) data = "No reading filed";
            var lines = data.Split('\n');
            foreach (string reading in lines)
            {
                top += lines.Length > 2 ? .050f : .064f;
                int split = reading.IndexOf('%');
                if (split <= 0 || !float.TryParse(reading.Substring(0, split), System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float percent))
                {
                    Ink(page, reading, .46f, top, .485f, .055f, 24, Dim);
                    continue;
                }
                Ink(page, reading, .46f, top, .155f, .05f, 24, Paper);
                var track = TerminalUI.Panel("Scale", page, .62f, top + .012f, .325f, .026f, Well);
                TerminalUI.Panel("Reading", track.transform, 0, 0, Mathf.Clamp01(percent / 100f), 1, tint);
                for (int column = 1; column < 25; column++)
                    Stroke(track.transform, column / 25f, 0, .005f, 1, TerminalUI.Dark);
            }
        }

        private void Sky(Transform parent, Contact contact)
        {
            var art = Artwork(parent, "ArcadiaFirstLight", 0, 0, 1, 1);
            art.GetComponent<RawImage>().material = sky;
            SetPlanetArt(sky, contact);
        }

        public static void SetPlanetArt(Material material, Contact contact)
        {
            material.SetFloat("_Record", contact?.IllustrationSeed ?? -1);
            material.SetFloat("_Springs", contact != null && contact.AcidSprings ? 1 : 0);
            if (contact == null) return;
            Color tint = contact.AcidSprings ? new Color32(90, 226, 183, 255)
                : Color.HSVToRGB(Mathf.Repeat(contact.IllustrationSeed * .618034f, 1), .48f, .94f);
            material.SetColor("_Tint", tint);
        }

        private static TMP_Text Centre(Transform parent, string text, float top, float height, int size, Color colour)
        {
            var line = Ink(parent, text, .06f, top, .88f, height, size, colour);
            line.alignment = TextAlignmentOptions.Center;
            line.textWrappingMode = TextWrappingModes.NoWrap;
            return line;
        }

        private static RectTransform Artwork(Transform owner, string asset, float x, float y, float width, float height)
        {
            var rect = TerminalUI.Rect(asset, owner, x, y, width, height);
            var picture = rect.gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            picture.texture = Resources.Load<Texture2D>(asset);
            return rect;
        }

        private void ShowEnding()
        {
            // The invitation from the opening is underneath the illustration. Reveal it on logoff.
            var field = TerminalUI.Panel("Standby phosphor", page, 0, 0, 1, 1, Color.white);
            field.raycastTarget = false;
            field.material = wake;
            var writing = TerminalUI.Rect("Final log", page, 0, 0, 1, 1);
            endingInk = writing.gameObject.AddComponent<CanvasGroup>();
            Sky(writing, null);
            flyby = Artwork(writing, "ArcadiaFlyby", 148f/640, 83f/360, .5f, .4f).GetComponent<RawImage>();

            Centre(writing, "A R C A D I A", .05f, .059f, 27, Ochre);
            for (int side = -1; side <= 1; side += 2)
            {
                // Three pixel stripes form a wing on each side of the ship name.
                for (int i = 0; i < 3; i++)
                {
                    float length = (78 - i * 18) / 640f;
                    float start = .5f + side * (59 + 3 * i) / 640f;
                    Stroke(writing, start + (side < 0 ? -length : 0), (22 + 5 * i) / 360f,
                        length, 3f/360, i == 0 ? Paper : i == 1 ? Ochre : new Color32(218,124,60,255));
                }
            }

            // Separate offset lettering keeps the shadow crisp on the projected CRT.
            var shadow = Centre(writing, "MISSION COMPLETE", .116f, .154f, 96, new Color32(43,74,165,255));
            shadow.rectTransform.anchoredPosition = new Vector2(4,0);
            var title = Centre(writing, "MISSION COMPLETE", .107f, .154f, 96, Color.white);
            title.characterSpacing = shadow.characterSpacing = 3;
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(Paper, Paper, new Color32(170,202,255,255), new Color32(170,202,255,255));

            string log = archive.Count switch
            {
                0 => "Final survey archived.",
                1 => "1 contact logged on this flight.",
                _ => $"{archive.Count} contacts logged on this flight."
            };
            Centre(writing, log, .694f, .065f, 27, Dim);
            Centre(writing, "you can sleep now.", .751f, .08f, 37, Ochre);
            var row = TerminalUI.Rect("Log controls", writing, 0, 0, 1, 1);
            choices = row.gameObject.AddComponent<CanvasGroup>();
            TerminalButton read = null;
            if (archive.Count > 0)
                read = Key(row, "Open survey log", .218f, .862f, .27f, .077f,
                    () => { records = true; Draw(); });
            returnKey = Key(row, "Log off", read ? .512f : .365f, .862f, .27f, .077f, SignOff);
            farewell = Centre(page, "goodnight.", .576f, .12f, 42, Dim);
            farewell.transform.SetSiblingIndex(1);
            farewell.gameObject.SetActive(false);
            UpdateLight();
        }

        private void LeaveArchive()
        {
            if (signingOff || TerminalTransition.IsActive) return;
            if (filed)
            {
                records = false;
                Draw();
            }
            SignOff();
        }

        private void SignOff()
        {
            if (signingOff || TerminalTransition.IsActive) return;
            signingOff = true;
            signOffTime = Time.unscaledTime;
            if (music) music.FadeOut();
            if (!filed)
            {
                returnKey.interactable = false;
                return;
            }
            endingInk.interactable = false;
            endingInk.blocksRaycasts = false;
            farewell.gameObject.SetActive(true);
        }

        private void UpdateLight()
        {
            bool still = GamePreferences.ReducedMotion;
            float phase = still ? .25f : Mathf.Repeat((Time.unscaledTime - arrival) / 5.5f, 1);
            float pulse = still ? .65f : .6f + .22f * Mathf.Cos(phase * Mathf.PI * 2);
            float dim = signingOff ? Mathf.Clamp01((Time.unscaledTime - signOffTime) / GoodnightDuration) : 0;
            wake.SetFloat("_ReducedMotion", still ? 1 : 0);
            wake.SetFloat("_Phase", phase);
            wake.SetFloat("_Pulse", pulse);
            wake.SetFloat("_Reveal", 1 - dim * .85f);
            display.SetArchiveSpill((.2f + .8f * pulse) * (1 - dim));
            if (signingOff)
            {
                endingInk.alpha = still ? 0 : 1 - Mathf.SmoothStep(0, 1, Mathf.Min(1, dim * 2.4f));
                return;
            }

            float elapsed = Time.unscaledTime - arrival;
            // Frames are separate projections of the hull, ordered across six columns and ten rows.
            float approach = still ? 1 : Mathf.SmoothStep(0, 1, elapsed / 4.8f);
            float orbit = still ? 0 : Mathf.Max(0, elapsed - 4.8f);
            float roll = approach * (.84f + .15f * Mathf.Sin(orbit * .54f));
            int frame = Mathf.RoundToInt(roll * 59);
            flyby.uvRect = new Rect((frame % 6) / 6f, (9 - frame / 6) / 10f, 1f / 6, 1f / 10);
            var vessel = flyby.rectTransform;
            float size = .58f + .45f * approach + .03f * Mathf.Sin(orbit * .44f);
            vessel.localScale = new Vector3(size, size, 1);
            vessel.anchoredPosition = new Vector2(-445 * (1 - approach) + 59 * Mathf.Sin(orbit * .41f),
                -57 * (1 - approach) + 9 * Mathf.Sin(orbit * .73f));

            choices.alpha = still ? 1 : Mathf.SmoothStep(0, 1, (elapsed - .58f) / .35f);
            choices.blocksRaycasts = choices.interactable = choices.alpha >= .9f;
            if (choices.interactable && !selectedDefault)
            {
                selectedDefault = true;
                EventSystem.current.SetSelectedGameObject(choices.GetComponentInChildren<TerminalButton>().gameObject);
            }
        }

        private void OnDestroy()
        {
            if (wake) Destroy(wake);
            if (sky) Destroy(sky);
            if (signalGlass) Destroy(signalGlass);
        }

        private void Move(int step)
        {
            index=(index+step+archive.Count)%archive.Count;
            Draw();
        }
        private void ToggleSignal()
        {
            if(listening) receiver.Stop();
            else { receiver.clip=archive[index].Signal; receiver.Play(); }
            listening=receiver.isPlaying;
            UpdateListenKey();
        }
        private void UpdateListenKey()
        {
            if (cursor) cursor.gameObject.SetActive(listening);
            if(listenKey) listenKey.GetComponentInChildren<TMP_Text>().text=listening ? "Stop recording" : "Play recording";
        }
    }
}