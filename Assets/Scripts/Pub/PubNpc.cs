using System;
using UnityEngine;

namespace PatatesJoe.Pub
{
    // Serialized into prefabs: append new entries, never reorder.
    public enum PubMood { Idle = 0, Drink = 1, Talk = 2, Laugh = 3, Wipe = 4, Nap = 5 }

    /// <summary>
    /// A pub guest that moves its joints in an endless loop. The moods are code, not clips: every guest runs at its own
    /// speed and phase, so a full room never moves in step. The server's walk is driven by
    /// <see cref="PubAmbienceController"/>.
    /// </summary>
    public sealed class PubNpc : MonoBehaviour
    {
        /// <summary>Joint angles in degrees. Arms: minus lifts forward. Fore: minus bends the elbow.</summary>
        struct Pose
        {
            public Vector3 Body, Head, ArmL, ArmR, ForeL, ForeR;
            public float LegL, LegR, Lift;
        }

        [Header("Joints. Legs only for guests that walk.")]
        [SerializeField] Transform body;
        [SerializeField] Transform head;
        [SerializeField] Transform armL, armR, foreL, foreR;
        [SerializeField] Transform legL, legR;
        [Tooltip("Where a carried pint stands.")]
        [SerializeField] Transform hand;
        [Header("Loop")]
        [SerializeField] PubMood mood;
        [SerializeField, Range(0.3f, 2)] float speed = 1;
        [Tooltip("Start of the loop, in seconds. Give neighbours different ones.")]
        [SerializeField] float phase;
        [Tooltip("Degrees the upper arms are lifted at rest, so the hands lie on the table. Short guests need more.")]
        [SerializeField, Range(0, 90)] float armRest = 42;

        Pose _pose;
        Vector3 _bodyRest;
        float _stride;

        public Transform Hand => hand;
        public bool Walking { get; set; }
        public bool Carrying { get; set; }
        /// <summary>0 upright, 1 arm stretched out over the table.</summary>
        public float Reach { get; set; }

        void Awake()
        {
            _bodyRest = body.localPosition;
            _pose = Target();
            Apply();
        }

        /// <summary>Tells the legs how far the figure moved, so that the feet do not slide.</summary>
        public void Walked(float distance) => _stride += distance;

        void Update()
        {
            float t = 1 - Mathf.Exp(-9 * Time.deltaTime);
            var target = Target();
            _pose.Body = Vector3.Lerp(_pose.Body, target.Body, t);
            _pose.Head = Vector3.Lerp(_pose.Head, target.Head, t);
            _pose.ArmL = Vector3.Lerp(_pose.ArmL, target.ArmL, t);
            _pose.ArmR = Vector3.Lerp(_pose.ArmR, target.ArmR, t);
            _pose.ForeL = Vector3.Lerp(_pose.ForeL, target.ForeL, t);
            _pose.ForeR = Vector3.Lerp(_pose.ForeR, target.ForeR, t);
            _pose.LegL = Mathf.Lerp(_pose.LegL, target.LegL, t);
            _pose.LegR = Mathf.Lerp(_pose.LegR, target.LegR, t);
            _pose.Lift = Mathf.Lerp(_pose.Lift, target.Lift, t);
            Apply();
        }

        void Apply()
        {
            body.localPosition = _bodyRest + Vector3.up * _pose.Lift;
            body.localRotation = Quaternion.Euler(_pose.Body);
            head.localRotation = Quaternion.Euler(_pose.Head);
            armL.localRotation = Quaternion.Euler(_pose.ArmL);
            armR.localRotation = Quaternion.Euler(_pose.ArmR);
            foreL.localRotation = Quaternion.Euler(_pose.ForeL);
            foreR.localRotation = Quaternion.Euler(_pose.ForeR);
            if (legL == null) return;
            legL.localRotation = Quaternion.Euler(_pose.LegL, 0, 0);
            legR.localRotation = Quaternion.Euler(_pose.LegR, 0, 0);
        }

        Pose Target()
        {
            float time = Time.time * speed + phase;
            if (Walking || Reach > 0 || Carrying) return Serving(time);
            switch (mood)
            {
                case PubMood.Drink: return Drinking(time);
                case PubMood.Talk: return Talking(time);
                case PubMood.Laugh: return Laughing(time);
                case PubMood.Wipe: return Wiping(time);
                case PubMood.Nap: return Napping(time);
                default: return Resting(time);
            }
        }

        static float Wave(float time, float perSecond, float offset = 0) => Mathf.Sin((time * perSecond + offset) * Mathf.PI * 2);

        /// <summary>Share of a cycle spent in a window: rises, holds and falls, 0 outside.</summary>
        static float Window(float time, float cycle, float from, float to)
        {
            float t = Mathf.Repeat(time, cycle);
            return Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, from + 0.5f, t)) * Mathf.SmoothStep(1, 0, Mathf.InverseLerp(to - 0.5f, to, t));
        }

        Pose Resting(float time) => new Pose
        {
            Body = new Vector3(2 + Wave(time, 0.22f) * 1.2f, Wave(time, 0.05f) * 4, 0),
            Head = new Vector3(Wave(time, 0.22f, 0.2f) * 2, Wave(time, 0.07f, 0.4f) * 26, 0),
            ArmL = new Vector3(-armRest, 0, -6), ForeL = new Vector3(-62, 0, 0),
            ArmR = new Vector3(-armRest, 0, 6), ForeR = new Vector3(-62, 0, 0)
        };

        Pose Drinking(float time)
        {
            var pose = Resting(time);
            float sip = Window(time, 9, 1, 3.6f), cheers = Window(time, 9, 5.5f, 7);
            pose.ArmR = Vector3.Lerp(pose.ArmR, new Vector3(-62, -8, 10), sip);
            pose.ForeR = Vector3.Lerp(pose.ForeR, new Vector3(-104, 0, 0), sip);
            pose.Head = Vector3.Lerp(pose.Head, new Vector3(-20, 0, 0), sip);
            pose.ArmR = Vector3.Lerp(pose.ArmR, new Vector3(-112, 0, 14), cheers);
            pose.ForeR = Vector3.Lerp(pose.ForeR, new Vector3(-24, 0, 0), cheers);
            return pose;
        }

        Pose Talking(float time)
        {
            var pose = Resting(time);
            float active = Window(time, 11, 0, 7);
            pose.Body += new Vector3(6, 0, 0) * active;
            pose.Head += new Vector3(Wave(time, 1.1f) * 5, Wave(time, 0.31f) * 8, 0) * active;
            pose.ArmL = Vector3.Lerp(pose.ArmL, new Vector3(-48 + Wave(time, 0.8f) * 14, 0, -24), active);
            pose.ForeL = Vector3.Lerp(pose.ForeL, new Vector3(-70 + Wave(time, 0.8f, 0.2f) * 24, 0, 0), active);
            pose.ArmR = Vector3.Lerp(pose.ArmR, new Vector3(-44 + Wave(time, 0.55f, 0.5f) * 12, 0, 18), active);
            return pose;
        }

        Pose Laughing(float time)
        {
            var pose = Resting(time);
            float laugh = Window(time, 8, 1, 4.5f);
            pose.Body = Vector3.Lerp(pose.Body, new Vector3(-9 + Wave(time, 3) * 2.5f, 0, 0), laugh);
            pose.Head = Vector3.Lerp(pose.Head, new Vector3(-17 + Wave(time, 3, 0.2f) * 4, 0, 0), laugh);
            pose.ArmL = Vector3.Lerp(pose.ArmL, new Vector3(-24, 0, -8), laugh);
            pose.ForeL = Vector3.Lerp(pose.ForeL, new Vector3(-96, 0, 0), laugh); // Hand on the belly.
            pose.Lift = Mathf.Abs(Wave(time, 1.5f)) * 0.12f * laugh;
            return pose;
        }

        Pose Wiping(float time)
        {
            var pose = Resting(time);
            pose.Body = new Vector3(9, Wave(time, 0.35f) * 7, 0);
            pose.ArmR = new Vector3(-52, Wave(time, 0.35f) * 26, 4);
            pose.ForeR = new Vector3(-34, 0, 0);
            return pose;
        }

        static Pose Napping(float time) => new Pose
        {
            Body = new Vector3(20 + Wave(time, 0.16f) * 2.4f, 0, 0),
            Head = new Vector3(34 + Wave(time, 0.16f, 0.15f) * 3, 0, 8),
            ArmL = new Vector3(-58, 0, 8), ForeL = new Vector3(-40, 0, 0),
            ArmR = new Vector3(-58, 0, -8), ForeR = new Vector3(-40, 0, 0)
        };

        Pose Serving(float time)
        {
            float swing = Walking ? Mathf.Sin(_stride * 1.05f) : 0;
            var pose = new Pose
            {
                Body = new Vector3(Walking ? 4 : 0, swing * 3, swing * 2),
                Head = new Vector3(0, -swing * 3, 0),
                ArmL = new Vector3(swing * 24, 0, -6), ForeL = new Vector3(-16, 0, 0),
                ArmR = Carrying ? new Vector3(-75, 0, 6) : new Vector3(-swing * 24, 0, 6),
                ForeR = new Vector3(Carrying ? -45 : -16, 0, 0),
                LegL = -swing * 26, LegR = swing * 26,
                Lift = Walking ? Mathf.Abs(Mathf.Cos(_stride * 1.05f)) * 0.12f : 0
            };
            if (Reach <= 0) return pose;
            pose.Body = Vector3.Lerp(pose.Body, new Vector3(17, 0, 0), Reach);
            pose.Head = Vector3.Lerp(pose.Head, new Vector3(8, 0, 0), Reach);
            pose.ArmR = Vector3.Lerp(pose.ArmR, new Vector3(-118, 0, 0), Reach);
            pose.ForeR = Vector3.Lerp(pose.ForeR, new Vector3(-10, 0, 0), Reach);
            return pose;
        }
    }
}
