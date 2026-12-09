using System;
using Unity.Mathematics;
using UnityEngine;

namespace UniSplines.Samples.Showcase
{
    public sealed class BallReturn : SplineConsumer
    {
        [SerializeField] Rigidbody[] _balls = Array.Empty<Rigidbody>();
        [SerializeField] float _dropHeight = 1f;
        [SerializeField] float _catchRadius = 1f;
        [SerializeField] float _floor = -1f;

        public int Returns { get; private set; }

        public int BallCount => _balls.Length;

        public Rigidbody GetBall(int index)
        {
            return _balls[index];
        }

        protected override bool UsesSamples => false;

        protected override bool RunsEveryTick => true;

        protected override void Run()
        {
            if (!Application.isPlaying || Spline == null) return;
            var end = Spline.EvaluatePosition(1.0);
            var catchSq = _catchRadius * _catchRadius;
            for (var i = 0; i < _balls.Length; i++)
            {
                var ball = _balls[i];
                float3 position = ball.position;
                if (position.y > _floor && math.distancesq(position, end) > catchSq) continue;
                ball.position = Spline.EvaluatePosition(0.0) + new float3(0f, _dropHeight, 0f);
                ball.linearVelocity = Vector3.zero;
                ball.angularVelocity = Vector3.zero;
                Returns++;
            }
        }
    }
}
