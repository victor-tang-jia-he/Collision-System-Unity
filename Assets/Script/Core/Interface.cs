using UnityEngine;

namespace KawaiiCollider
{
    public interface ISphereCollider
    {
        public float Radius { get; }
    };

    public interface IBoxCollider
    {
        public Vector3 HalfExtend { get; }
    };

    public interface ICapsuleCollider
    {
        public float Radius{ get; }
        public float Height { get; }
    };

}