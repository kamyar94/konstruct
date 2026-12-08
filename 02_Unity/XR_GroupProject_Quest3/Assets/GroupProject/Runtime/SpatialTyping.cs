using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

namespace XRE.GroupProject
{
    // Text entry with the XR Interaction Toolkit's spatial keyboard
    public sealed class SpatialTyping : MonoBehaviour
    {
        const string ManagerPrefab = "XRI Global Keyboard Manager";

        // Where the keyboard opens
        public const float Distance = 0.60f, MinDownDeg = 25f, MaxDownDeg = 45f;

        // The keys are sized for a laser ray
        public const float KeyPitch = 0.034f, MinKeyPitch = 0.030f;

        // The key labels grow by up to this much, so they read at arm's length
        public const float KeyLabelGrowth = 1.25f;

        public const float PlateMarginMetres = 0.024f, PlateRadiusMetres = 0.024f, PlateAlpha = 0.92f;

        public const string IdleHint = "Tap Voice and speak to type";
        public const string SpeechOffHint = "Voice typing needs online speech recognition: Windows Settings, Privacy and security, Speech.";

        public static SpatialTyping Instance { get; private set; }
        public static bool KeyboardOpen => Instance != null && Instance.Keyboard != null && Instance.Keyboard.isOpen;

        public static bool Busy => KeyboardOpen || (Instance != null && Instance.listening) || VirtualKeyboard.Typing;

        Button voiceButton;
        UiSkin voiceSkin;
        UiShapes voiceIcon;
        TMP_Text voiceLabel, voiceNote;
        TMP_InputField current;
        bool listening, shownListening = true;
        string note = "";
        bool noteWarns;
        float noteUntil;
        bool sized, styled;
        Image plate, face;
        RectTransform voiceBar;
        readonly System.Collections.Generic.List<XRKeyboardKey> shiftKeys = new System.Collections.Generic.List<XRKeyboardKey>();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        DictationRecognizer dictation;
#endif

        public bool Ready => GlobalNonNativeKeyboard.instance != null && GlobalNonNativeKeyboard.instance.keyboard != null;
        public XRKeyboard Keyboard => GlobalNonNativeKeyboard.instance != null ? GlobalNonNativeKeyboard.instance.keyboard : null;
        public bool Listening => listening;
        public TMP_InputField Current => current;
        public string Hint => voiceNote != null ? voiceNote.text : "";

        void Awake()
        {
            Instance = this;
            if (GlobalNonNativeKeyboard.instance == null)
            {
                var prefab = Resources.Load<GameObject>(ManagerPrefab);
                if (prefab != null) Instantiate(prefab).name = ManagerPrefab;
            }
            if (Keyboard != null)
            {
                Keyboard.onTextUpdated.AddListener(args =>
                {
                    if (current != null && current.text != args.keyboardText) current.text = args.keyboardText;
                });
                Keyboard.onClosed.AddListener(_ =>
                {
                    StopListening();
                    Focus(current, false);
                    if (current != null) current.DeactivateInputField();
                    current = null;
                });
                BuildVoiceBar();
            }
        }

        void OnDestroy()
        {
            StopListening();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            dictation?.Dispose();
            dictation = null;
#endif
            if (Instance == this) Instance = null;
        }

        // Connects every text field under root, so selecting one opens the keyboard for it
        public void Attach(Transform root)
        {
            foreach (var field in root.GetComponentsInChildren<TMP_InputField>(true))
            {
                var f = field;
                f.shouldHideSoftKeyboard = true;
                f.onSelect.AddListener(_ => Open(f));
            }
        }

        public void Open(TMP_InputField field)
        {
            if (!Ready || field == null) return;
            bool wasOpen = Keyboard.isOpen;
            if (current != field) Focus(current, false);
            current = field;
            Focus(field, true);
            GlobalNonNativeKeyboard.instance.ShowKeyboard(field, true);
            if (!styled) Restyle();
            if (!sized) SizeKeyboard();
            else UpdatePlate();
            if (!wasOpen) PlaceKeyboard(field);
        }

        public float MeasuredKeyPitch()
        {
            if (Keyboard == null) return 0f;
            var keys = Keyboard.GetComponentsInChildren<XRKeyboardKey>(false);
            if (keys.Length < 2) keys = Keyboard.GetComponentsInChildren<XRKeyboardKey>(true);
            if (keys.Length < 2) return 0f;
            Vector3 Centre(XRKeyboardKey k)
            {
                var rt = (RectTransform)k.transform;
                return rt.TransformPoint(rt.rect.center);
            }
            XRKeyboardKey Find(string c)
            {
                foreach (var k in keys) if (string.Equals(k.character, c, System.StringComparison.OrdinalIgnoreCase)) return k;
                return null;
            }
            foreach (var (a, b) in new[] { ("q", "w"), ("1", "2") })
            {
                var ka = Find(a);
                var kb = Find(b);
                if (ka != null && kb != null)
                {
                    float d = Vector3.Distance(Centre(ka), Centre(kb));
                    if (d > 1e-4f) return d;
                }
            }
            var nearest = new System.Collections.Generic.List<float>();
            for (int i = 0; i < keys.Length; i++)
            {
                float best = float.MaxValue;
                for (int j = 0; j < keys.Length; j++)
                    if (i != j) best = Mathf.Min(best, Vector3.Distance(Centre(keys[i]), Centre(keys[j])));
                if (best > 1e-4f && best < float.MaxValue) nearest.Add(best);
            }
            if (nearest.Count == 0) return 0f;
            nearest.Sort();
            return nearest[nearest.Count / 2];
        }

        public float KeyPitchNow => MeasuredKeyPitch();

        void SizeKeyboard()
        {
            if (Keyboard == null) return;
            Canvas.ForceUpdateCanvases();
            float pitch = MeasuredKeyPitch();
            if (pitch > 1e-4f)
            {
                sized = true;
                Keyboard.transform.localScale *= KeyPitch / pitch;
            }
            foreach (var key in Keyboard.GetComponentsInChildren<XRKeyboardKey>(true))
            {
                var t = key.textComponent;
                if (t == null || t.enableAutoSizing) continue;
                float size = t.fontSize;
                t.fontSizeMin = size;
                t.fontSizeMax = size * KeyLabelGrowth;
                t.enableAutoSizing = true;
            }
            UpdatePlate();
        }

        public const int KeyboardSortingOrder = 20;

        void BuildPlate(Canvas canvas)
        {
            if (!canvas.isRootCanvas) canvas.overrideSorting = true;
            canvas.sortingOrder = KeyboardSortingOrder;
            var go = new GameObject("Keyboard Plate", typeof(RectTransform));
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetAsFirstSibling();
            var own = go.AddComponent<Canvas>();
            own.overrideSorting = true;
            own.sortingLayerID = canvas.sortingLayerID;
            own.sortingOrder = KeyboardSortingOrder - 1;
            plate = go.AddComponent<Image>();
            plate.raycastTarget = false;
            var c = UiKit.Backdrop;
            c.a = PlateAlpha;
            plate.color = c;
            UpdatePlate();
        }

        void UpdatePlate()
        {
            if (plate == null) return;
            var canvas = (RectTransform)plate.rectTransform.parent;
            float unit = Mathf.Max(1e-6f, canvas.lossyScale.x), margin = PlateMarginMetres / unit;
            if (!ShownBounds(canvas, out var bounds)) bounds = canvas.rect;
            var rt = plate.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = bounds.center - canvas.rect.center;
            rt.sizeDelta = bounds.size + 2f * margin * Vector2.one;
            UiSprites.Round(plate, PlateRadiusMetres / unit);
        }

        // Whether an image of the keyboard shows
        static bool Shows(Image img)
        {
            if (!img.isActiveAndEnabled || img.color.a < 0.5f) return false;
            var group = img.GetComponentInParent<CanvasGroup>();
            return group == null || group.alpha >= 0.5f;
        }

        bool ShownBounds(RectTransform canvas, out Rect bounds)
        {
            var corners = new Vector3[4];
            Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
            foreach (var img in canvas.GetComponentsInChildren<Image>(false))
            {
                if (img == plate || !Shows(img)) continue;
                img.rectTransform.GetWorldCorners(corners);
                foreach (var c in corners)
                {
                    Vector2 p = canvas.InverseTransformPoint(c);
                    min = Vector2.Min(min, p);
                    max = Vector2.Max(max, p);
                }
            }
            bounds = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            return min.x <= max.x && min.y <= max.y;
        }

        // the keyboard in the trainer's colours

        // The keyboard as one of the trainer's panels
        void Restyle()
        {
            styled = true;
            if (face != null) face.color = UiKit.Surface;
            foreach (var key in Keyboard.GetComponentsInChildren<XRKeyboardKey>(true))
            {
                if (key.keyFunction is UnityEngine.XR.Interaction.Toolkit.Samples.SpatialKeyboard.KeyFunctions.ShiftFunction) shiftKeys.Add(key);
                Paint(key);
            }
            Keyboard.onShifted.AddListener(_ =>
            {
                foreach (var key in shiftKeys) Paint(key);
            });
            HidePreview();
        }

        void Paint(XRKeyboardKey key)
        {
            bool enter = IsEnter(key), chosen = shiftKeys.Contains(key) && (Keyboard.shifted || Keyboard.capsLocked);
            key.colors = KeyColours(enter, chosen);
            Color ink = enter ? UiKit.AccentInk : UiKit.Text;
            if (key.targetGraphic != null) key.targetGraphic.color = WithAlpha(Color.white, key.targetGraphic.color.a);
            if (key.textComponent != null) key.textComponent.color = WithAlpha(ink, key.textComponent.color.a);
            if (key.iconComponent != null) key.iconComponent.color = WithAlpha(ink, key.iconComponent.color.a);
            if (key.highlightComponent != null) key.highlightComponent.color = UiKit.Accent;
        }

        public static bool IsEnter(XRKeyboardKey key) => key.keyCode == KeyCode.Return || key.keyCode == KeyCode.KeypadEnter;

        // A key's fills by state, as the tablet's buttons
        public static ColorBlock KeyColours(bool enter, bool chosen)
        {
            Color fill = enter ? UiKit.Accent : chosen ? UiKit.AccentSoft : UiKit.Surface3;
            return new ColorBlock
            {
                normalColor = fill,
                selectedColor = fill,
                highlightedColor = enter ? UiKit.AccentHover : UiKit.SurfaceHover,
                pressedColor = enter ? UiKit.AccentPressed : UiKit.Inset,
                disabledColor = WithAlpha(fill, UiSkin.DisabledAlpha),
                colorMultiplier = 1f,
                fadeDuration = UiSkin.EaseSeconds,
            };
        }

        static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        // The keyboard's own text field stays but draws nothing and takes no ray
        void HidePreview()
        {
            foreach (var field in Keyboard.GetComponentsInChildren<TMP_InputField>(true))
            {
                var group = field.GetComponent<CanvasGroup>();
                if (group == null) group = field.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.blocksRaycasts = false;
            }
        }

        public void Close()
        {
            StopListening();
            if (Ready && Keyboard.isOpen) GlobalNonNativeKeyboard.instance.HideKeyboard();
        }

        static void Focus(TMP_InputField field, bool on)
        {
            if (field == null) return;
            var skin = field.GetComponent<UiFieldSkin>();
            if (skin != null) skin.Focused = on;
        }

        // where the keyboard opens

        // A scene's own place for the keyboard
        public static System.Func<Transform, TMP_InputField, bool> PlaceOverride;

        void PlaceKeyboard(TMP_InputField field)
        {
            if (Keyboard != null && PlaceOverride != null && PlaceOverride(Keyboard.transform, field)) return;
            var cam = Camera.main;
            if (cam == null || Keyboard == null) return;
            Vector3 eye = cam.transform.position;
            float height = KeyboardHeight();
            float fieldDown = 15f;
            if (field != null)
            {
                var r = ((RectTransform)field.transform).rect;
                Vector3 d = field.transform.TransformPoint(new Vector3(r.center.x, r.yMin, 0f)) - eye;
                fieldDown = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            }
            Pose p = KeyboardPose(eye, cam.transform.forward, fieldDown, height);
            Keyboard.transform.SetPositionAndRotation(p.position, p.rotation);
            for (int i = 0; i < 6; i++)
            {
                float over = fieldDown + 3f - DownAngle(eye, TopEdge());
                float down = DownAngle(eye, p.position);
                if (over <= 0.1f || down >= MaxDownDeg) break;
                p = PoseAt(eye, cam.transform.forward, Mathf.Min(down + over, MaxDownDeg));
                Keyboard.transform.SetPositionAndRotation(p.position, p.rotation);
            }
        }

        // Degrees below eye level of a point
        public static float DownAngle(Vector3 eye, Vector3 point)
        {
            Vector3 d = point - eye;
            return -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        }

        // The highest point of what shows of the keyboard, on its middle line
        public Vector3 TopEdge()
        {
            var t = Keyboard.transform;
            float top = float.NegativeInfinity;
            var corners = new Vector3[4];
            foreach (var img in Keyboard.GetComponentsInChildren<Image>(false))
            {
                if (!Shows(img)) continue;
                img.rectTransform.GetWorldCorners(corners);
                foreach (var c in corners) top = Mathf.Max(top, Vector3.Dot(c - t.position, t.up));
            }
            if (float.IsNegativeInfinity(top)) top = KeyboardHeight() / 2f;
            return t.position + t.up * top;
        }

        float KeyboardHeight()
        {
            var canvas = Keyboard.GetComponentInChildren<Canvas>(true);
            if (canvas == null) return 0.25f;
            var corners = new Vector3[4];
            ((RectTransform)canvas.transform).GetWorldCorners(corners);
            return Mathf.Clamp((corners[1] - corners[0]).magnitude, 0.05f, 1f);
        }

        // The keyboard's pose
        public static Pose KeyboardPose(Vector3 eye, Vector3 gaze, float fieldDownDeg, float keyboardHeight)
        {
            float half = Mathf.Atan2(keyboardHeight / 2f, Distance) * Mathf.Rad2Deg;
            return PoseAt(eye, gaze, Mathf.Clamp(fieldDownDeg + half + 4f, MinDownDeg, MaxDownDeg));
        }

        static Pose PoseAt(Vector3 eye, Vector3 gaze, float downDeg)
        {
            Vector3 flat = new Vector3(gaze.x, 0f, gaze.z);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            flat.Normalize();
            float down = downDeg * Mathf.Deg2Rad;
            Vector3 pos = eye + flat * (Distance * Mathf.Cos(down)) + Vector3.down * (Distance * Mathf.Sin(down));
            Vector3 look = pos - eye;
            return new Pose(pos, Quaternion.LookRotation(look.normalized, Vector3.up));
        }

        void BuildVoiceBar()
        {
            var canvas = Keyboard.GetComponentInChildren<Canvas>(true);
            if (canvas == null) return;
            var rect = ((RectTransform)canvas.transform).rect;
            Image background = null;
            float largest = 0f;
            foreach (var img in canvas.GetComponentsInChildren<Image>(true))
            {
                if (img.color.a < 0.5f || img.sprite == null) continue;
                var r = img.rectTransform.rect;
                if (r.width * r.height > largest) { largest = r.width * r.height; background = img; }
            }
            float h = Mathf.Max(30f, rect.height * 0.15f), barH = h * 1.36f, gap = h * 0.18f;
            var holder = new GameObject("Voice Typing", typeof(RectTransform)).GetComponent<RectTransform>();
            holder.SetParent(canvas.transform, false);
            holder.anchorMin = new Vector2(0f, 1f);
            holder.anchorMax = new Vector2(1f, 1f);
            holder.pivot = new Vector2(0.5f, 0f);
            holder.anchoredPosition = new Vector2(0f, gap);
            holder.sizeDelta = new Vector2(0f, barH);
            var bar = holder.gameObject.AddComponent<Image>();
            bar.raycastTarget = false;
            bar.color = UiKit.Surface;
            if (background != null && background.sprite != null)
            {
                bar.sprite = background.sprite;
                bar.type = background.type;
                bar.pixelsPerUnitMultiplier = background.pixelsPerUnitMultiplier;
            }
            else UiSprites.Round(bar, barH / 2f);
            face = background;
            float pad = (barH - h) / 2f, w = h * 3f;
            voiceButton = UiKit.Button(holder, "Voice Key", "Voice", new Vector2(rect.width - pad - w, pad), new Vector2(w, h), UiVariant.Secondary, ToggleListening, h * 0.42f, h / 2f);
            voiceSkin = voiceButton.GetComponent<UiSkin>();
            voiceLabel = voiceSkin.Text;
            voiceLabel.margin = new Vector4(h * 0.95f, 0f, h * 0.3f, 0f);
            voiceIcon = UiKit.Shapes(voiceButton.transform, "Mic", new Vector2(h * 0.38f, h * 0.2f), new Vector2(h * 0.6f, h * 0.6f));
            voiceSkin.Tinted.Add(voiceIcon);
            UiParts.MicIcon(voiceIcon, Color.white);
            voiceSkin.Refresh(true);
            voiceNote = UiKit.OneLine(holder, "Voice Note", IdleHint, new Vector2(pad * 2f, 0f), new Vector2(rect.width - w - pad * 4f, barH), h * 0.36f, UiKit.Muted);
            voiceBar = holder;
            BuildPlate(canvas);
            UiKit.GammaVertexColours(canvas.rootCanvas);
            ShowState();
        }

        void Update()
        {
            if (voiceButton == null) return;
            ShowState();
        }

        void ShowState()
        {
            if (listening != shownListening)
            {
                shownListening = listening;
                voiceLabel.text = listening ? "Stop" : "Voice";
                voiceSkin.Variant = listening ? UiVariant.Primary : UiVariant.Secondary;
            }
            bool showNote = listening || Time.unscaledTime < noteUntil;
            string text = showNote && note.Length > 0 ? note : IdleHint;
            if (voiceNote.text != text) voiceNote.text = text;
            voiceNote.color = showNote && noteWarns ? UiKit.Caution : UiKit.Muted;
        }

        void Note(string text, float seconds = 6f, bool warns = false)
        {
            note = text;
            noteWarns = warns;
            noteUntil = Time.unscaledTime + seconds;
        }

        public void ToggleListening()
        {
            if (listening) StopListening();
            else StartListening();
        }

        void StartListening()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (Keyboard == null || !Keyboard.isOpen) return;
            Narrator.SilenceForTyping();
            try
            {
                if (dictation == null)
                {
                    dictation = new DictationRecognizer { AutoSilenceTimeoutSeconds = 6f, InitialSilenceTimeoutSeconds = 8f };
                    dictation.DictationHypothesis += text => Note(text);
                    dictation.DictationResult += (text, confidence) => TypeText(text);
                    dictation.DictationComplete += cause =>
                    {
                        listening = false;
                        if (cause != DictationCompletionCause.Complete && cause != DictationCompletionCause.Canceled)
                            Note(cause == DictationCompletionCause.TimeoutExceeded ? "Nothing heard. Tap Voice to try again." : "Voice typing stopped.");
                    };
                    dictation.DictationError += (error, hresult) =>
                    {
                        listening = false;
                        Note(hresult == unchecked((int)0x80045509) ? SpeechOffHint : "Voice typing is not available right now.", 10f, true);
                        Debug.LogWarning($"[XRE] Voice typing: {error} ({hresult:X8})");
                    };
                }
                if (dictation.Status != SpeechSystemStatus.Running) dictation.Start();
                listening = true;
                Note("Listening", 60f);
            }
            catch (System.Exception e)
            {
                listening = false;
                Note("Voice typing is not available on this computer.", 10f, true);
                Debug.LogWarning("[XRE] Voice typing not started: " + e.Message);
            }
#else
            Note("Voice typing works on Windows only.", 6f, true);
#endif
        }

        void StopListening()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (dictation != null && dictation.Status == SpeechSystemStatus.Running) dictation.Stop();
#endif
            listening = false;
        }

        void TypeText(string said)
        {
            if (Keyboard == null || string.IsNullOrWhiteSpace(said)) return;
            string before = Keyboard.text ?? "";
            Keyboard.UpdateText(Join(before, said).Substring(before.Length));   // inserted at the caret
            Note("Typed: " + said);
        }

        public static string Join(string before, string said)
        {
            said = (said ?? "").Trim();
            if (said.Length == 0) return before ?? "";
            if (string.IsNullOrEmpty(before)) return char.ToUpperInvariant(said[0]) + said.Substring(1);
            return before + (char.IsWhiteSpace(before[before.Length - 1]) ? "" : " ") + said;
        }
    }
}
