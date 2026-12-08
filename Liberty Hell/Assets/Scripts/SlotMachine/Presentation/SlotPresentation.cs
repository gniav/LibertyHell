using System;
using UnityEngine;

namespace LibertyHell.SlotMachine
{
    public sealed class SlotPresentation : MonoBehaviour
    {
        [SerializeField] private TextMesh firstReel;
        [SerializeField] private TextMesh secondReel;
        [SerializeField] private TextMesh thirdReel;
        [SerializeField] private Transform firstDrum;
        [SerializeField] private Transform secondDrum;
        [SerializeField] private Transform thirdDrum;
        [SerializeField] private Transform[] extraDrums = Array.Empty<Transform>();
        [SerializeField, Min(0.1f)] private float spinDuration = 2f;
        [SerializeField] private AudioClip rollingSound;
        [SerializeField] private AudioClip ambientMusic;
        [SerializeField, Range(0f, 1f)] private float ambientVolume = 0.2f;

        [SerializeField] private Material drumMaterial;
        // Angles relative to the starting rotation, in SlotSymbol order.
        [SerializeField] private float[] stopAngles = { 0f, 302.7f, 244.6f, 185.6f, 128.3f };

        private Transform[] drums;
        private Renderer[] drumRenderers;
        private Quaternion[] initialRotations;
        private float[] angles = new float[3];
        private float[] startAngles = new float[3];
        private float[] targetAngles = new float[3];
        private SlotResult result;
        private float elapsedTime;
        private bool paused;
        private bool spinning;
        private AudioSource rollingSource;
        private readonly System.Random soundRandom = new System.Random();
        private int lastSoundVariant = -1;
        private static readonly float[] RollingPitches = { 0.9438743f, 1f, 1.0594631f };
        private string firstInitial;
        private string secondInitial;
        private string thirdInitial;
        private const string Symbols = "ABXYH";

        public bool IsSpinning => spinning;
        public event Action SpinFinished;

        private void Awake()
        {
            if (rollingSound != null)
            {
                rollingSource = gameObject.AddComponent<AudioSource>();
                rollingSource.playOnAwake = false;
                rollingSource.spatialBlend = 0f;
            }
            if (ambientMusic != null)
            {
                var ambientSource = gameObject.AddComponent<AudioSource>();
                ambientSource.playOnAwake = false;
                ambientSource.spatialBlend = 0f;
                ambientSource.clip = ambientMusic;
                ambientSource.loop = true;
                ambientSource.volume = ambientVolume;
                ambientSource.Play();
            }
            if (firstReel != null) firstInitial = firstReel.text;
            if (secondReel != null) secondInitial = secondReel.text;
            if (thirdReel != null) thirdInitial = thirdReel.text;
            // A scene already open in the editor can still hold the old imported
            // drum material after assets change on disk. Resolve the visual setup
            // when entering play mode so the result is never shown with that material.
            if (firstDrum == null || secondDrum == null || thirdDrum == null)
            {
                var model = GameObject.Find("Slot Machine Model");
                var root = model != null ? model.transform.Find("drums") : null;
                if (root != null)
                {
                    firstDrum = root.Find("Cylinder");
                    secondDrum = root.Find("Cylinder.001");
                    thirdDrum = root.Find("Cylinder.002");
                }
            }
            if (firstDrum == null || secondDrum == null || thirdDrum == null) return;
            drums = new Transform[3 + extraDrums.Length];
            drums[0] = firstDrum; drums[1] = secondDrum; drums[2] = thirdDrum;
            Array.Copy(extraDrums, 0, drums, 3, extraDrums.Length);
            drumRenderers = new Renderer[drums.Length];
            initialRotations = new Quaternion[drums.Length];
            angles = new float[drums.Length];
            startAngles = new float[drums.Length];
            targetAngles = new float[drums.Length];
            var reelMaterial = drumMaterial != null ? drumMaterial : Resources.Load<Material>("SlotMachine/ReelSymbols");
            for (int i = 0; i < drums.Length; i++)
            {
                initialRotations[i] = drums[i].localRotation;
                drumRenderers[i] = drums[i].GetComponent<Renderer>();
                if (reelMaterial != null && drumRenderers[i] != null &&
                    (drumMaterial != null || drumRenderers[i].sharedMaterial == null ||
                     drumRenderers[i].sharedMaterial.shader != reelMaterial.shader))
                    drumRenderers[i].sharedMaterial = reelMaterial;
            }
        }

        public void ResetDisplay()
        {
            CancelSpin();
            if (firstReel != null) firstReel.text = firstInitial;
            if (secondReel != null) secondReel.text = secondInitial;
            if (thirdReel != null) thirdReel.text = thirdInitial;
            if (drums == null) return;
            for (int i = 0; i < drums.Length; i++)
            {
                angles[i] = 0f;
                ApplyDrum(i, 0f);
            }
        }

        public bool StartSpin(SlotResult spinResult)
        {
            if (spinning || firstReel == null || secondReel == null || thirdReel == null ||
                spinResult.ReelCount != (drums == null ? 3 : drums.Length))
                return false;
            result = spinResult;
            elapsedTime = 0f;
            paused = false;
            spinning = true;
            if (rollingSource != null)
            {
                int variant = soundRandom.Next(RollingPitches.Length - (lastSoundVariant < 0 ? 0 : 1));
                if (lastSoundVariant >= 0 && variant >= lastSoundVariant) variant++;
                lastSoundVariant = variant;
                rollingSource.pitch = RollingPitches[variant];
                rollingSource.PlayOneShot(rollingSound);
            }
            if (drums != null)
            {
                for (int i = 0; i < drums.Length; i++)
                {
                    startAngles[i] = angles[i];
                    float destination = stopAngles[(int)result[i]];
                    targetAngles[i] = angles[i] + 720f + i * 360f + Mathf.Repeat(destination - angles[i], 360f);
                }
            }
            return true;
        }

        public void SetPaused(bool isPaused)
        {
            if (paused == isPaused) return;
            paused = isPaused;
            if (rollingSource == null) return;
            if (paused) rollingSource.Pause();
            else rollingSource.UnPause();
        }

        public void CancelSpin()
        {
            spinning = false;
            paused = false;
            if (rollingSource != null) rollingSource.Stop();
        }

        private void Update()
        {
            if (!spinning || paused) return;
            elapsedTime += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsedTime / spinDuration);
            float easing = 1f - Mathf.Pow(1f - progress, 3f);
            if (drums != null)
                for (int i = 0; i < drums.Length; i++)
                {
                    angles[i] = Mathf.Lerp(startAngles[i], targetAngles[i], easing);
                    ApplyDrum(i, angles[i]);
                }
            if (progress >= 1f)
            {
                firstReel.text = result.First.ToString();
                secondReel.text = result.Second.ToString();
                thirdReel.text = result.Third.ToString();
                if (drums != null)
                {
                    for (int i = 0; i < drums.Length; i++)
                    {
                        angles[i] = Mathf.Repeat(targetAngles[i], 360f);
                        ApplyDrum(i, angles[i]);
                    }
                }
                spinning = false;
                SpinFinished?.Invoke();
                return;
            }
            int frame = (int)(elapsedTime * 12f);
            firstReel.text = Symbols[frame % Symbols.Length].ToString();
            secondReel.text = Symbols[(frame + 1) % Symbols.Length].ToString();
            thirdReel.text = Symbols[(frame + 2) % Symbols.Length].ToString();
        }

        private void ApplyDrum(int index, float angle) =>
            drums[index].localRotation = initialRotations[index] * Quaternion.AngleAxis(angle, Vector3.forward);

        private void OnDisable() => CancelSpin();
    }
}
