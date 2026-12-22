// A PAW slider with log-style steps: each notch to the right is a bigger value, with tidy increments.
// Per decade the steps are 1.0-1.9 by 0.1, 2.0-4.8 by 0.2, 5.0-9.5 by 0.5 (times the decade), so a 0.01-32 m
// range reads 0.01, 0.011 ... 0.1, 0.11 ... 1, 1.1 ... 10, 11 ... 30, 32.
// signed = true mirrors the steps around zero (for offsets): -32 ... -0.011, -0.01, 0, 0.01, 0.011 ... 32.
// withZero = true adds a 0 notch at the left end of an unsigned slider.
// KSP's "#" numeric-slider toggle still works and accepts any value in range.
// The control/registration pattern follows BDArmory's UI_FloatSemiLogRange (itself based on Infernal Robotics).

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using KSP.UI;
using KSP.UI.Screens;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BDArmoryProcPanels
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Property | AttributeTargets.Field)]
    public class UI_FloatStepLogRange : UI_FloatRange
    {
        public bool signed = false;
        public bool withZero = false;

        List<float> steps;
        float builtMin = float.NaN, builtMax = float.NaN;
        bool builtSigned, builtZero;

        public UI_FloatStepLogRange() { }

        public List<float> Steps
        {
            get
            {
                if (steps == null || builtMin != minValue || builtMax != maxValue || builtSigned != signed || builtZero != withZero)
                {
                    steps = BuildSteps(minValue, maxValue, signed, withZero);
                    builtMin = minValue; builtMax = maxValue; builtSigned = signed; builtZero = withZero;
                }
                return steps;
            }
        }

        static readonly float[] Mantissas = BuildMantissas();
        static float[] BuildMantissas()
        {
            List<float> m = new List<float>();
            for (int i = 10; i < 20; i++) m.Add(i / 10f);        // 1.0 .. 1.9
            for (int i = 20; i < 50; i += 2) m.Add(i / 10f);     // 2.0 .. 4.8
            for (int i = 50; i < 100; i += 5) m.Add(i / 10f);    // 5.0 .. 9.5
            return m.ToArray();
        }

        // For signed sliders, min is the smallest non-zero magnitude and max the largest magnitude.
        public static List<float> BuildSteps(float min, float max, bool signed, bool withZero)
        {
            float lo = Mathf.Max(Mathf.Abs(signed ? (min > 0 ? min : 0.01f) : min), 1e-4f);
            float hi = Mathf.Max(Mathf.Abs(max), lo);
            List<float> mags = new List<float>();
            int d0 = Mathf.FloorToInt(Mathf.Log10(lo) + 1e-4f), d1 = Mathf.CeilToInt(Mathf.Log10(hi)) + 1;
            for (int d = d0; d <= d1; d++)
            {
                double scale = Math.Pow(10, d);
                for (int i = 0; i < Mantissas.Length; i++)
                {
                    float v = (float)Math.Round(Mantissas[i] * scale, 6);
                    if (v < lo * 0.9999f || v > hi * 1.0001f) continue;
                    if (mags.Count == 0 || v > mags[mags.Count - 1] * 1.0001f) mags.Add(v);
                }
            }
            if (mags.Count == 0 || mags[0] > lo * 1.0001f) mags.Insert(0, lo);
            if (mags[mags.Count - 1] < hi * 0.9999f) mags.Add(hi);

            List<float> s = new List<float>();
            if (signed)
            {
                for (int i = mags.Count - 1; i >= 0; i--) s.Add(-mags[i]);
                s.Add(0f);
                s.AddRange(mags);
            }
            else
            {
                if (withZero) s.Add(0f);
                s.AddRange(mags);
            }
            return s;
        }

        public static int NearestIndex(List<float> s, float v)
        {
            int lo = 0, hi = s.Count - 1;
            if (v <= s[lo]) return lo;
            if (v >= s[hi]) return hi;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (s[mid] <= v) lo = mid; else hi = mid;
            }
            return (v - s[lo] <= s[hi] - v) ? lo : hi;
        }

        public float Clamp(float v)
        {
            List<float> s = Steps;
            return Mathf.Clamp(v, s[0], s[s.Count - 1]);
        }
    }

    [UI_FloatStepLogRange]
    public class UIPartActionFloatStepLogRange : UIPartActionFieldItem
    {
        UI_FloatStepLogRange Range { get { return (UI_FloatStepLogRange)control; } }
        public TextMeshProUGUI fieldName;
        public TextMeshProUGUI fieldValue;
        public Slider slider;
        public GameObject numericContainer;
        public TextMeshProUGUI fieldNameNumeric;
        public TMP_InputField inputField;
        bool blockSliderUpdate, numericSliders;
        float lastDisplayedValue = float.NaN;

        static void CopyChildren(GameObject src, Transform dstParent, Dictionary<GameObject, GameObject> map)
        {
            for (int i = 0; i < src.transform.childCount; i++)
            {
                Transform sc = src.transform.GetChild(i);
                GameObject copy = Instantiate(sc.gameObject);
                copy.transform.SetParent(dstParent, false);
                copy.transform.localPosition = sc.localPosition;
                RectTransform rtc = copy.transform as RectTransform, rt = sc as RectTransform;
                if (rtc != null && rt != null) { rtc.offsetMax = rt.offsetMax; rtc.offsetMin = rt.offsetMin; }
                map[sc.gameObject] = copy;
                MapChildren(sc.gameObject, copy, map);
            }
        }

        static void MapChildren(GameObject src, GameObject dst, Dictionary<GameObject, GameObject> map)
        {
            for (int i = 0; i < src.transform.childCount; i++)
            {
                map[src.transform.GetChild(i).gameObject] = dst.transform.GetChild(i).gameObject;
                MapChildren(src.transform.GetChild(i).gameObject, dst.transform.GetChild(i).gameObject, map);
            }
        }

        // Builds this control by copying the look of KSP's own float slider.
        public static UIPartActionFloatStepLogRange CreateTemplate(UIPartActionFloatRange src)
        {
            GameObject go = new GameObject("UIPartActionFloatStepLogRange", typeof(UIPartActionFloatStepLogRange));
            UIPartActionFloatStepLogRange item = go.GetComponent<UIPartActionFloatStepLogRange>();
            go.SetActive(false);

            RectTransform rtc = go.AddComponent<RectTransform>(), rt = src.transform as RectTransform;
            rtc.offsetMin = rt.offsetMin; rtc.offsetMax = rt.offsetMax; rtc.anchorMin = rt.anchorMin; rtc.anchorMax = rt.anchorMax;
            LayoutElement lec = go.AddComponent<LayoutElement>(), le = src.GetComponent<LayoutElement>();
            lec.flexibleHeight = le.flexibleHeight; lec.flexibleWidth = le.flexibleWidth;
            lec.minHeight = le.minHeight; lec.minWidth = le.minWidth;
            lec.preferredHeight = le.preferredHeight; lec.preferredWidth = le.preferredWidth;
            lec.layoutPriority = le.layoutPriority;

            Dictionary<GameObject, GameObject> map = new Dictionary<GameObject, GameObject>();
            CopyChildren(src.gameObject, go.transform, map);
            item.fieldName = map[src.fieldName.gameObject].GetComponent<TextMeshProUGUI>();
            item.fieldValue = map[src.fieldAmount.gameObject].GetComponent<TextMeshProUGUI>();
            item.slider = map[src.slider.gameObject].GetComponent<Slider>();
            item.numericContainer = map[src.numericContainer];
            item.inputField = map[src.inputField.gameObject].GetComponent<TMP_InputField>();
            item.fieldNameNumeric = map[src.fieldNameNumeric.gameObject].GetComponent<TextMeshProUGUI>();
            return item;
        }

        public override void Setup(UIPartActionWindow window, Part part, PartModule partModule, UI_Scene scene, UI_Control control, BaseField field)
        {
            base.Setup(window, part, partModule, scene, control, field);
            fieldName.text = field.guiName;
            fieldNameNumeric.text = field.guiName;
            SetupSlider();
            UpdateDisplay(Value);
            slider.onValueChanged.AddListener(OnSliderChanged);
            inputField.onValueChanged.AddListener(OnNumericValueChanged);
            inputField.onSubmit.AddListener(OnNumericSubmitted);
            inputField.onSelect.AddListener(s => AddInputFieldLock(s));
            inputField.onDeselect.AddListener(s => { OnNumericSubmitted(s); RemoveInputfieldLock(); });
        }

        void SetupSlider()
        {
            blockSliderUpdate = true;
            slider.wholeNumbers = true;
            slider.minValue = 0;
            slider.maxValue = Range.Steps.Count - 1;
            blockSliderUpdate = false;
        }

        float Value { get { return field.GetValue<float>(field.host); } }

        string Format(float v)
        {
            string units = string.IsNullOrEmpty(field.guiUnits) ? "" : " " + field.guiUnits.Trim();
            return v.ToString(Mathf.Abs(v) < 0.1f && v != 0 ? "0.#####" : "0.####", CultureInfo.CurrentCulture) + units;
        }

        void UpdateDisplay(float v)
        {
            if (numericSliders != Window.NumericSliders)
            {
                numericSliders = Window.NumericSliders;
                slider.gameObject.SetActive(!numericSliders);
                numericContainer.SetActive(numericSliders);
            }
            if (slider.maxValue != Range.Steps.Count - 1) SetupSlider();
            blockSliderUpdate = true;
            lastDisplayedValue = v;
            fieldValue.text = Format(v);
            if (numericSliders) inputField.text = v.ToString("0.######", CultureInfo.CurrentCulture);
            else slider.value = UI_FloatStepLogRange.NearestIndex(Range.Steps, v);
            blockSliderUpdate = false;
        }

        bool CanEdit()
        {
            if (control != null && control.requireFullControl) return InputLockManager.IsUnlocked(ControlTypes.TWEAKABLES_FULLONLY);
            return InputLockManager.IsUnlocked(ControlTypes.TWEAKABLES_ANYCONTROL);
        }

        void OnSliderChanged(float idx)
        {
            if (blockSliderUpdate || !CanEdit()) return;
            List<float> s = Range.Steps;
            float v = s[Mathf.Clamp(Mathf.RoundToInt(idx), 0, s.Count - 1)];
            SetFieldValue(v);
            UpdateDisplay(v);
        }

        void OnNumericSubmitted(string str)
        {
            float v;
            if (float.TryParse(str, NumberStyles.Float, CultureInfo.CurrentCulture, out v) || float.TryParse(str, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
            {
                v = Range.Clamp(v); // typed values are exact, not snapped to the steps
                SetFieldValue(v);
                UpdateDisplay(v);
            }
        }

        void OnNumericValueChanged(string str)
        {
            if (inputField.wasCanceled) OnNumericSubmitted(str);
        }

        public override void UpdateItem()
        {
            float v = Value;
            if (v == lastDisplayedValue && numericSliders == Window.NumericSliders && slider.maxValue == Range.Steps.Count - 1) return;
            UpdateDisplay(v);
        }
    }

    // Registers the slider with KSP's part action window once the controller exists in each editor/flight scene.
    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class UIPartActionFloatStepLogRangeRegistration : MonoBehaviour
    {
        static bool loaded;
        Coroutine register;

        void Start()
        {
            if (loaded) { Destroy(gameObject); return; }
            loaded = true;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (register != null) StopCoroutine(register);
            register = null;
            if (!(HighLogic.LoadedSceneIsEditor || HighLogic.LoadedSceneIsFlight)) return;
            register = StartCoroutine(Register());
        }

        IEnumerator Register()
        {
            UIPartActionController controller;
            while ((controller = UIPartActionController.Instance) == null) yield return null;

            FieldInfo typesField = controller.GetType().GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
                .First(f => f.FieldType == typeof(List<Type>));
            List<Type> types;
            UIPartActionFloatRange floatRange = null;
            while ((types = (List<Type>)typesField.GetValue(controller)) == null || types.Count == 0
                || (floatRange = (UIPartActionFloatRange)controller.fieldPrefabs.Find(c => c != null && c.GetType() == typeof(UIPartActionFloatRange))) == null)
                yield return null;

            if (!types.Contains(typeof(UI_FloatStepLogRange)))
            {
                controller.fieldPrefabs.Add(UIPartActionFloatStepLogRange.CreateTemplate(floatRange));
                types.Add(typeof(UI_FloatStepLogRange));
            }
            register = null;
        }
    }
}
