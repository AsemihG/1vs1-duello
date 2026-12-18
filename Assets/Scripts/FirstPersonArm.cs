using System.Collections.Generic;
using UnityEngine;

namespace TacticalArena
{
    /// <summary>
    /// One first-person glove with finger bones. Its clips live in the same FBX (Art/Source/fp_anims.py) and are
    /// sampled by progress 0..1, so gameplay timers stay in charge of how long a reload or a draw takes.
    /// The rest pose is the weapon grip. Sockets (right arm only) carry the movement of the weapon and its parts.
    /// </summary>
    public class FirstPersonArm
    {
        public readonly Transform Root;

        private readonly GameObject model;
        private readonly Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
        private readonly Transform[] bones;
        private readonly Vector3[] restPos;
        private readonly Quaternion[] restRot;
        private readonly Dictionary<string, Transform> sockets = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Matrix4x4> socketRest = new Dictionary<string, Matrix4x4>();
        private bool resting = true;

        /// <param name="root">Wrapper made by HumanCharacter.BuildFpArm, model as its only child.</param>
        public FirstPersonArm(Transform root, string grip)
        {
            Root = root;
            model = root.GetChild(0).gameObject;
            foreach (AnimationClip clip in Resources.LoadAll<AnimationClip>("Weapons/SM_FP_" + grip))
                clips[clip.name.Substring(clip.name.LastIndexOf('|') + 1)] = clip;

            // The importer adds a player that starts the first clip by itself and overwrites every sampled pose.
            foreach (Animation player in model.GetComponentsInChildren<Animation>(true)) player.enabled = false;

            bones = model.GetComponentsInChildren<Transform>(true);
            restPos = new Vector3[bones.Length];
            restRot = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                restPos[i] = bones[i].localPosition;
                restRot[i] = bones[i].localRotation;
                if (!bones[i].name.StartsWith("S_")) continue;
                sockets[bones[i].name] = bones[i];
                socketRest[bones[i].name] = (root.worldToLocalMatrix * bones[i].localToWorldMatrix).inverse;
            }
            // The bounds of the grip pose do not cover a hand reaching for a magazine.
            foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) r.updateWhenOffscreen = true;
        }

        public void Play(string clip, float progress)
        {
            if (!clips.TryGetValue(clip, out AnimationClip c))
            {
                Rest();
                return;
            }
            c.SampleAnimation(model, Mathf.Clamp01(progress) * c.length);
            resting = false;
        }

        public void Rest()
        {
            if (resting) return;
            for (int i = 0; i < bones.Length; i++) bones[i].SetLocalPositionAndRotation(restPos[i], restRot[i]);
            resting = true;
        }

        /// <summary>Movement of a socket away from its rest pose, in weapon space before the rig is scaled.</summary>
        public void Socket(string name, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            if (resting || !sockets.TryGetValue(name, out Transform t)) return;
            Matrix4x4 m = Root.worldToLocalMatrix * t.localToWorldMatrix * socketRest[name];
            pos = m.GetColumn(3);
            rot = m.rotation;
        }
    }
}
