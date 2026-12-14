using Survival.Domain.Heroes;
using Survival.Domain.Roster;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Survival.Unity
{
    /// <summary>
    /// Plays the Design Blender dragon: rest bind pose, the 1s wing flap, the walk ExtraClip,
    /// and the Theme A attack (EmberfangAttack.Spec: frames 0–30, then 0.5 s rest, repeat) with the
    /// fireball and breath-flare particles driven by <see cref="BlenderRigAttackDriver"/>.
    /// Custom bone names. Rejects a Mixamo EMBERFANG_rig.fbx.
    /// Metallic and roughness always bind. Base and normal stay embedded when import keeps them;
    /// otherwise the loose PNGs bind.
    /// Do not bake axis conversion, do not scale one axis, do not retarget,
    /// and do not write the imported root rotation or edit bones.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class EmberfangActor : MonoBehaviour
    {
        private Animator? _animator;
        private PlayableGraph _graph;
        private AnimationPlayableOutput _output;
        private AnimationClipPlayable _playable;
        private GameObject? _instance;
        private bool _ready;
        private bool _loop;
        private float _length;
        private float _time;
        private string _pose = EmberfangMotion.RestPoseName;
        private BlenderRigAttackDriver? _attack;
        private bool _attackMode;

        public bool Built => _ready;
        public string Pose => _pose;
        public float ClipLength => _length;
        public Bounds VisibleBounds { get; private set; }
        public BlenderRigAttackDriver? AttackDriver => _attack;

        public void Build()
        {
            BuildLights();
            var path = "Assets/" + EmberfangMotion.RestThemePackRel;
            if (path.EndsWith(EmberfangMotion.RejectedMixamoFileName, System.StringComparison.Ordinal))
            {
                Debug.LogError("Emberfang rejected Mixamo file " + EmberfangMotion.RejectedMixamoFileName);
                return;
            }

#if UNITY_EDITOR
            if (RigAssetCache.First("emberbody|" + path))
            {
                EnsureImport(path, poseName: null, takeName: null);
            }
#endif
            var prefab = PlayerAssets.Load<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError("Emberfang dragon rig missing. " + path);
                return;
            }

            _instance = Instantiate(prefab, transform);
            _instance.name = "EmberfangDragonRig";
            _attack = new BlenderRigAttackDriver(EmberfangAttack.Spec, EmberfangMotion.ThemePackDir, transform);
            _attack.Calibrate(_instance);
            _animator = _instance.GetComponent<Animator>() ?? _instance.AddComponent<Animator>();
            var avatar = LoadGenericAvatar(path);
            if (avatar != null && avatar.isHuman)
            {
                Debug.LogWarning("Emberfang: ignoring a human avatar. This rig uses the Design bone names.");
                avatar = null;
            }

            if (avatar != null)
            {
                _animator.avatar = avatar;
            }

            _animator.runtimeAnimatorController = null;
            _animator.applyRootMotion = false;
            _animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            WarnIfBoneMissing(EmberfangMotion.BoneRoot);
            WarnIfBoneMissing(EmberfangMotion.BoneWing);
            EnableLit(_instance);
            VisibleBounds = Encapsulate(_instance);
            _graph = PlayableGraph.Create("EmberfangDragonRig");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _output = AnimationPlayableOutput.Create(_graph, "Emberfang", _animator);
            _graph.Play();
            _ready = true;
            ShowRest();
        }

        public bool PlayPose(string poseName)
        {
            if (!_ready)
            {
                return false;
            }

            if (string.Equals(poseName, EmberfangMotion.AttackPoseName, System.StringComparison.Ordinal))
            {
                return PlayAttack();
            }

            StopAttack();
            if (string.Equals(poseName, EmberfangMotion.RestPoseName, System.StringComparison.Ordinal))
            {
                ShowRest();
                return true;
            }

            if (string.Equals(poseName, EmberfangMotion.FlapPoseName, System.StringComparison.Ordinal))
            {
                return PlayClip(
                    EmberfangMotion.FlapFileName,
                    EmberfangMotion.FlapPoseName,
                    EmberfangMotion.FlapTakeName,
                    EmberfangMotion.FlapLastFrame);
            }

            foreach (var extra in EmberfangMotion.ExtraClips)
            {
                if (string.Equals(poseName, extra.PoseName, System.StringComparison.Ordinal))
                {
                    return PlayClip(extra.FileName, extra.PoseName, extra.TakeName, extra.LastFrame);
                }
            }

            Debug.LogWarning("Emberfang unknown pose. " + poseName);
            return false;
        }

        private bool PlayAttack()
        {
            if (_attack == null)
            {
                return false;
            }

            StopAttack();
            if (!PlayClip(EmberfangAttack.FileName, BlenderRigAttackSpec.PoseName, BlenderRigAttackSpec.TakeName, BlenderRigAttackSpec.LastFrame))
            {
                return false;
            }

            _loop = false;
            _attackMode = true;
            _time = 0f;
            _attack.Activate(SampleAttackFrame);
            SampleAttackFrame(BlenderRigAttackSpec.FirstFrame);
            _attack.Tick(BlenderRigAttackSpec.FirstFrame, true, 0);
            return true;
        }

        private void TickAttack()
        {
            if (!_playable.IsValid() || _attack == null)
            {
                return;
            }

            _time += Time.unscaledDeltaTime;
            var frame = BlenderRigAttackSpec.CycleFrame(_time, out var inClip, out var cycle);
            SampleAttackFrame(frame);
            _attack.Tick(frame, inClip, cycle);
        }

        private void SampleAttackFrame(float frame)
        {
            if (!_playable.IsValid())
            {
                return;
            }

            var seconds = frame / BlenderRigAttackSpec.FrameRate;
            if (_length > 0.05f)
            {
                seconds = Mathf.Min(seconds, _length - 0.0005f);
            }

            _playable.SetTime(seconds);
            _graph.Evaluate(0f);
        }

        private void StopAttack()
        {
            if (!_attackMode)
            {
                return;
            }

            _attackMode = false;
            _attack?.Deactivate();
        }

        private void ShowRest()
        {
            StopAttack();
            if (_playable.IsValid())
            {
                _playable.Destroy();
            }

            _animator?.Rebind();
            _animator?.Update(0f);
            _pose = EmberfangMotion.RestPoseName;
            _loop = false;
            _length = 0f;
            _time = 0f;
        }

        private bool PlayClip(string fileName, string poseName, string takeName, int lastFrame)
        {
            var clip = LoadClip(fileName, poseName, takeName, lastFrame);
            if (clip == null || clip.empty || clip.length < 0.2f)
            {
                Debug.LogError(
                    "Emberfang clip missing. take=" + takeName +
                    " file=" + fileName);
                return false;
            }

            if (_playable.IsValid())
            {
                _playable.Destroy();
            }

            _playable = AnimationClipPlayable.Create(_graph, clip);
            _output.SetSourcePlayable(_playable);
            _playable.SetDuration(clip.length);
            _playable.SetTime(0d);
            _playable.SetSpeed(1d);
            _length = clip.length;
            _time = 0f;
            _loop = true;
            _pose = poseName;
            _graph.Evaluate(0f);
            return true;
        }

        private void Update()
        {
            if (_attackMode)
            {
                TickAttack();
                return;
            }

            if (!_ready || !_loop || !_playable.IsValid())
            {
                return;
            }

            _time += Time.unscaledDeltaTime;
            if (string.Equals(_pose, BattleDeath.PoseName, System.StringComparison.Ordinal))
            {
                // The death plays once and holds the lie.
                _time = Mathf.Min(_time, Mathf.Max(0f, _length - 0.001f));
            }
            else if (_length > 0.05f)
            {
                _time %= _length;
            }

            _playable.SetTime(_time);
            _graph.Evaluate(0f);
        }

        private void OnDestroy()
        {
            _attack?.Dispose();
            if (_graph.IsValid())
            {
                _graph.Destroy();
            }
        }

        private static AnimationClip? LoadClip(string fileName, string poseName, string takeName, int lastFrame)
        {
            var path = "Assets/" + EmberfangMotion.ThemePackDir + "/" + fileName;
            var key = path + "|" + poseName + "|" + takeName + "|" + lastFrame;
            var cached = ActorClipCache.Get(key);
            if (cached != null)
            {
                return cached;
            }

#if UNITY_EDITOR
            EnsureImport(path, poseName, takeName, lastFrame);
#endif
            AnimationClip? named = null;
            AnimationClip? fallback = null;
            foreach (var obj in PlayerAssets.LoadAll(path))
            {
                if (obj is not AnimationClip clip || clip.name.StartsWith("__preview__"))
                {
                    continue;
                }

                if (string.Equals(clip.name, poseName, System.StringComparison.Ordinal))
                {
                    named = clip;
                    continue;
                }

                if (string.Equals(clip.name, "mixamo.com", System.StringComparison.Ordinal))
                {
                    continue;
                }

                fallback ??= clip;
            }

            return ActorClipCache.Put(key, named ?? fallback);
        }

        private static Avatar? LoadGenericAvatar(string path)
        {
            foreach (var obj in RigAssetCache.All(path))
            {
                if (obj is Avatar avatar && !avatar.isHuman)
                {
                    return avatar;
                }
            }

            return null;
        }

#if UNITY_EDITOR
        private static void EnsureImport(string path, string? poseName, string? takeName = null, int lastFrame = 0)
        {
            if (AssetImporter.GetAtPath(path) is not ModelImporter importer)
            {
                Debug.LogError("Emberfang importer missing. " + path);
                return;
            }

            var dirty = false;
            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                dirty = true;
            }

            if (importer.useFileScale)
            {
                importer.useFileScale = false;
                dirty = true;
            }

            if (Mathf.Abs(importer.globalScale - 1f) > 0.001f)
            {
                importer.globalScale = 1f;
                dirty = true;
            }

            if (importer.optimizeBones)
            {
                importer.optimizeBones = false;
                dirty = true;
            }

            if (importer.bakeAxisConversion)
            {
                importer.bakeAxisConversion = false;
                dirty = true;
            }

            if (!string.IsNullOrEmpty(poseName))
            {
                dirty |= PinClip(importer, poseName, takeName ?? string.Empty, lastFrame);
            }

            if (dirty)
            {
                importer.SaveAndReimport();
            }
        }

        private static bool PinClip(ModelImporter importer, string poseName, string takeName, int lastFrame)
        {
            var defaults = importer.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0)
            {
                Debug.LogError("Emberfang clip has no take. Wanted " + takeName + " pose=" + poseName);
                return false;
            }

            ModelImporterClipAnimation? best = null;
            var bestSpan = -1f;
            foreach (var candidate in defaults)
            {
                var span = candidate.lastFrame - candidate.firstFrame;
                var take = candidate.takeName ?? string.Empty;
                if (string.Equals(take, takeName, System.StringComparison.Ordinal) && span >= 1f)
                {
                    best = candidate;
                    break;
                }

                if (span > bestSpan)
                {
                    best = candidate;
                    bestSpan = span;
                }
            }

            if (best == null)
            {
                return false;
            }

            var already = importer.clipAnimations;
            if (already != null && already.Length == 1
                && string.Equals(already[0].name, poseName, System.StringComparison.Ordinal)
                && string.Equals(already[0].takeName, takeName, System.StringComparison.Ordinal)
                && already[0].loopTime
                && (lastFrame <= 0 || System.Math.Abs(already[0].lastFrame - lastFrame) < 0.01f))
            {
                return false;
            }

            best.name = poseName;
            best.takeName = takeName;
            if (lastFrame > 0)
            {
                best.lastFrame = lastFrame;
            }
            best.mirror = false;
            best.loopTime = true;
            best.loop = true;
            best.keepOriginalOrientation = true;
            best.keepOriginalPositionY = true;
            best.keepOriginalPositionXZ = true;
            importer.clipAnimations = new[] { best };
            return true;
        }
#endif

        private void WarnIfBoneMissing(string bone)
        {
            if (_instance == null)
            {
                return;
            }

            foreach (var t in _instance.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(t.name, bone, System.StringComparison.Ordinal))
                {
                    return;
                }
            }

            Debug.LogError("Emberfang bone missing. " + bone);
        }

        private static void EnableLit(GameObject root)
        {
            RosterPaint.Bind(
                root,
                EmberfangMotion.ThemePackDir,
                "emberfang_basecolor.png",
                "emberfang_normal.png",
                "emberfang_metallic.png",
                "emberfang_roughness.png",
                FighterNames.Emberfang,
                preferEmbeddedBaseAndNormal: true);
        }

        private static Bounds Encapsulate(GameObject root)
        {
            var seeded = false;
            var bounds = new Bounds(root.transform.position, Vector3.one);
            foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!seeded)
                {
                    bounds = rend.bounds;
                    seeded = true;
                }
                else
                {
                    bounds.Encapsulate(rend.bounds);
                }
            }

            return bounds;
        }

        private static void BuildLights()
        {
            if (ActorSceneLights.Suppressed)
            {
                return;
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.34f, 0.36f, 0.4f, 1f);
            var key = new GameObject("EmberfangKeyLight");
            var light = key.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.color = new Color(1f, 0.95f, 0.86f, 1f);
            light.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(38f, 150f, 0f);
            var fillGo = new GameObject("EmberfangFillLight");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.5f;
            fill.color = new Color(0.62f, 0.72f, 0.9f, 1f);
            fillGo.transform.rotation = Quaternion.Euler(16f, -30f, 0f);
        }
    }
}
