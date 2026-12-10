using System.Collections.Generic;
using Survival.Domain.Roster;
using UnityEngine;

namespace Survival.Unity
{
    /// <summary>
    /// Plays one of the preview_new_chars characters (Seraphine, Kaelen, Malzareth; see <see cref="NewCharMotion"/>) in
    /// the battle and the runner. It builds the body exactly as the New Characters Preview does (same atlas, cape on
    /// Spine2 with runtime spring chains, Seraphine's spear, Kaelen's sword props and inward-slash grip) through
    /// <see cref="NewCharsPreview.BuildUnit"/>, so a file Design swaps in place shows up in both. Nothing is re-rigged,
    /// re-weighted or re-baked: every pose is Design's own clip, sampled in place with the preview's crossfade.
    /// Same surface as <see cref="VorgathActor"/>: Build, PlayPose, Pose, Built, VisibleBounds, AttackSpeed.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public sealed class NewCharActor : MonoBehaviour
    {
        private NewCharSpec? _spec;
        private NewCharsPreview.Unit? _unit;
        private string _pose = NewCharMotion.RestPoseName;
        private bool _loop = true;
        private Bounds _bounds;

        // The rig root the Mixamo-style clips keep at 100 and the death clips set to 1 (positions in metres), found at rest.
        private Transform? _rigRoot;
        private float _rigRestScale = 1f;
        private Transform[]? _rigBones;
        private Vector3[]? _rigSaved;
        private static readonly Vector3 UntouchedPosition = new Vector3(1e6f, 1e6f, 1e6f);

        /// <summary>Attack take rate. 1 in the battle; the runner sets it so the contact lands on its release.</summary>
        public float AttackSpeed { get; set; } = 1f;

        /// <summary>Walk loop playback rate (runner foes, <see cref="Survival.Domain.Runner.RunnerWalkCadence"/>); 1 in the battle.</summary>
        public float WalkRate { get; set; } = 1f;

        public bool Built { get; private set; }
        public string Pose => _pose;
        public Bounds VisibleBounds => _bounds;

        /// <summary>Build <paramref name="rosterName"/> (a <see cref="FighterNames"/> value with a <see cref="NewCharMotion"/> spec).</summary>
        public void Build(string rosterName)
        {
            if (!NewCharMotion.TryFind(rosterName, out var spec))
            {
                Debug.LogError("NewCharActor: no NewCharMotion spec for " + rosterName);
                return;
            }

            Build(spec);
        }

        public void Build(NewCharSpec spec)
        {
            _spec = spec;
            var clips = new List<string> { NewCharMotion.IdlePoseName, NewCharMotion.WalkPoseName };
            var impacts = new List<BattleImpactKind>();
            foreach (var a in spec.Attacks)
            {
                clips.Add(a.Pose);
                impacts.Add(a.Impact);
            }

            // The battle death (BattleDeath), last and optional: {PREFIX}_dying.fbx, played once and held on the lie.
            clips.Add(BattleDeath.PoseName);

            var def = new NewCharsPreview.Def(
                spec.Folder,
                spec.Prefix,
                spec.Side == BattleSide.Hero,
                0f,
                0f,
                clips.ToArray(),
                impacts.ToArray(),
                Color.white,
                Color.white);
            _unit = NewCharsPreview.BuildUnit(def, transform);
            if (_unit == null)
            {
                return;
            }

            var missing = new List<string>();
            for (var i = 0; i < _unit.Clips.Count; i++)
            {
                if (_unit.Clips[i] == null && clips[i] != BattleDeath.PoseName)
                {
                    missing.Add(clips[i]);
                }
            }

            _unit.Clip = 0;
            _unit.Time = 0f;
            Sample(0f);
            _unit.Cloth?.ResetToRest();
            _bounds = MeasureLocal();
            Built = missing.Count == 0;
            if (!Built)
            {
                Debug.LogError(spec.Name + " clip missing: " + string.Join(", ", missing));
            }
        }

        public bool PlayPose(string poseName)
        {
            if (_unit == null || _spec == null)
            {
                return false;
            }

            var index = IndexOf(poseName);
            if (index >= 0 && _unit.Clips[index] == null)
            {
                // No death clip for this character yet: the battle falls back to its shrink.
                return false;
            }

            if (index < 0)
            {
                Debug.LogWarning(_spec.Name + " unknown pose. " + poseName);
                return false;
            }

            var loop = index <= 1;
            if (_pose == poseName && _loop == loop)
            {
                return true;
            }

            FindRigRoot();
            var crossesDeath = IsDying || string.Equals(poseName, BattleDeath.PoseName, System.StringComparison.Ordinal);
            NewCharsPreview.Snapshot(_unit);
            if (crossesDeath)
            {
                // The death clips are exported in metres under a unit-scale-1 root, the rest of the set in the Mixamo-style 100x root
                // with centimetre units. Bone positions of the two do not mix, so a crossfade into or out of a death would fold the
                // body to a point (or throw it 100x out). Cut instead.
                _unit.BlendLeft = 0f;
            }

            _pose = poseName;
            _loop = loop;
            _unit.Clip = index;
            _unit.Time = 0f;
            return true;
        }

        private int IndexOf(string poseName)
        {
            if (_unit == null)
            {
                return -1;
            }

            if (poseName == NewCharMotion.RestPoseName)
            {
                return 0;
            }

            var names = _unit.Def.Clips;
            for (var i = 0; i < names.Length; i++)
            {
                if (names[i] == poseName)
                {
                    return i;
                }
            }

            return -1;
        }

        private void Update()
        {
            var u = _unit;
            if (u == null)
            {
                return;
            }

            var dt = Time.deltaTime;
            var walkLoop = _loop && string.Equals(_pose, NewCharMotion.WalkPoseName, System.StringComparison.Ordinal);
            var dying = IsDying;
            u.Time += dt * (_loop ? (walkLoop ? Mathf.Max(0.05f, WalkRate) : 1f) : dying ? 1f : Mathf.Max(0.05f, AttackSpeed));
            var clip = u.Clips[u.Clip];
            var length = clip != null ? Mathf.Max(0.05f, clip.length) : 1f;
            Sample(_loop ? Mathf.Repeat(u.Time, length) : Mathf.Min(u.Time, length));
            if (u.BlendLeft > 0f)
            {
                u.BlendLeft = Mathf.Max(0f, u.BlendLeft - dt);
                var w = 1f - (u.BlendLeft / NewCharsPreview.Blend);
                w = w * w * (3f - (2f * w));
                for (var i = 0; i < u.Bones.Length; i++)
                {
                    var bone = u.Bones[i];
                    if (bone == null)
                    {
                        continue;
                    }

                    bone.localPosition = Vector3.Lerp(u.FromPos[i], bone.localPosition, w);
                    bone.localRotation = Quaternion.Slerp(u.FromRot[i], bone.localRotation, w);
                }
            }

            NewCharsPreview.HoldGrips(u);
        }

        /// <summary>One clip sample, then the preview's per-frame holds (scale pins, spear grip, in-place hips, props).</summary>
        private void Sample(float time)
        {
            var u = _unit;
            if (u == null)
            {
                return;
            }

            var clip = u.Clips[u.Clip];
            if (clip != null)
            {
                BlendShapeReset.Zero(u.Shaped);
                var dying = IsDying && _rigRoot != null && _rigBones != null && _rigSaved != null;
                if (dying)
                {
                    // Mark every bone position so the ones the death clip does not key can be told apart afterwards.
                    for (var i = 0; i < _rigBones!.Length; i++)
                    {
                        if (_rigBones[i] != null)
                        {
                            _rigSaved![i] = _rigBones[i].localPosition;
                            _rigBones[i].localPosition = UntouchedPosition;
                        }
                    }
                }

                clip.SampleAnimation(u.Model, time);
                if (dying)
                {
                    ConvertDeathPose();
                }
                else if (!IsDying)
                {
                    // Seraphine's scale pins put the 100x rig root of her Mixamo-style clips back after a sample.
                    NewCharsPreview.RestoreScales(u);
                }
                NewCharsPreview.ApplyStaffGrip(u);
            }

            // A death fall keeps its hips travel (the knee drop and the lie move the body), as in the preview.
            if (!IsDying)
            {
                NewCharsPreview.HoldHips(u);
            }

            NewCharsPreview.HoldGrips(u);
        }

        /// <summary>
        /// Finds the rig root the rest and walk clips keep at scale 100 (bone positions in hundredths of a metre under it). The
        /// death clips are exported in metres under a unit-scale root and set that root to 1 on their own, which shrinks the skin,
        /// bound to the 100x rig, to a hundredth of its size (a 1 cm body, only the cape showing). Called while a rest clip is
        /// still the pose.
        /// </summary>
        private void FindRigRoot()
        {
            if (_rigRoot != null || _unit == null)
            {
                return;
            }

            var model = _unit.Model.transform;
            foreach (var smr in _unit.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                for (var t = smr.rootBone; t != null && t != model; t = t.parent)
                {
                    if (t.localScale.x > 50f)
                    {
                        _rigRoot = t;
                        _rigRestScale = t.localScale.x;
                        var all = t.GetComponentsInChildren<Transform>(true);
                        _rigBones = new Transform[all.Length - 1];
                        System.Array.Copy(all, 1, _rigBones, 0, _rigBones.Length);
                        _rigSaved = new Vector3[_rigBones.Length];
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// After a death sample: bones the clip keyed are in metres under a root of scale 1. Put them in the rig's own convention
        /// (root at its rest scale, positions divided by it), which is the same pose in the world, so the skin binds as at rest.
        /// Bones the clip does not key keep the position they had.
        /// </summary>
        private void ConvertDeathPose()
        {
            var unitRoot = _rigRoot!.localScale.x < _rigRestScale * 0.5f;
            var k = unitRoot ? 1f / _rigRestScale : 1f;
            for (var i = 0; i < _rigBones!.Length; i++)
            {
                var bone = _rigBones[i];
                if (bone == null)
                {
                    continue;
                }

                var p = bone.localPosition;
                bone.localPosition = p.x == UntouchedPosition.x && p.y == UntouchedPosition.y && p.z == UntouchedPosition.z
                    ? _rigSaved![i]
                    : p * k;
            }

            if (unitRoot)
            {
                _rigRoot.localScale = Vector3.one * _rigRestScale;
            }
        }
        private bool IsDying => string.Equals(_pose, BattleDeath.PoseName, System.StringComparison.Ordinal);

        /// <summary>Visible renderers in this host's frame (the battle and runner measure with the host at the origin).</summary>
        private Bounds MeasureLocal()
        {
            var seeded = false;
            var bounds = new Bounds(Vector3.up, Vector3.one);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!(r is SkinnedMeshRenderer) && !(r is MeshRenderer))
                {
                    continue;
                }

                var b = r.bounds;
                var min = transform.InverseTransformPoint(b.min);
                var max = transform.InverseTransformPoint(b.max);
                var local = new Bounds((min + max) * 0.5f, Vector3.zero);
                local.Encapsulate(min);
                local.Encapsulate(max);
                if (!seeded)
                {
                    bounds = local;
                    seeded = true;
                }
                else
                {
                    bounds.Encapsulate(local);
                }
            }

            return bounds;
        }
    }
}
