using UnityEngine;

namespace UniSplines.Samples.Ropes
{
    public sealed class Spinner : MonoBehaviour
    {
        [SerializeField] Rigidbody _body;
        [SerializeField] Vector3 _axis = Vector3.forward;
        [SerializeField] float _speed = 120f;

        void FixedUpdate()
        {
            _body.MoveRotation(_body.rotation * Quaternion.AngleAxis(_speed * Time.fixedDeltaTime, _axis));
        }
    }
}
