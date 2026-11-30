using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// Turns the moving parts of the Blender-built estate halls (tools/build_estate.py): windmill sails, the sawmill's
    /// water wheel and the mine hoist (children named Spin_Disc_*, turned about their thinnest axis) and the quarry
    /// crane's boom (Spin_Up_*, swung slowly back and forth about the vertical).
    /// </summary>
    public sealed class Spinner : MonoBehaviour
    {
        public Vector3 Axis = Vector3.up;
        public float DegreesPerSecond = 40f;
        public float Swing; // > 0: swing back and forth by this many degrees instead of turning
        private Quaternion _rest;
        private float _phase;

        public static int Attach(GameObject root)
        {
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Spin_") || t.GetComponent<Spinner>() != null) continue;
                var s = t.gameObject.AddComponent<Spinner>();
                var mf = t.GetComponent<MeshFilter>();
                if (t.name.StartsWith("Spin_Up"))
                {
                    s.Axis = t.parent != null ? t.InverseTransformDirection(t.parent.up) : Vector3.up;
                    s.Swing = 35f; s.DegreesPerSecond = 0.35f;
                }
                else if (mf != null && mf.sharedMesh != null)
                {
                    var size = mf.sharedMesh.bounds.size;
                    s.Axis = size.x <= size.y && size.x <= size.z ? Vector3.right : size.y <= size.z ? Vector3.up : Vector3.forward;
                    s.DegreesPerSecond = t.name.Contains("Sails") ? 32f : t.name.Contains("Wheel") ? 48f : 70f;
                }
                s._phase = (t.position.x * 0.37f + t.position.z * 0.11f) % 6.28f;
                n++;
            }
            return n;
        }

        private void Awake() { _rest = transform.localRotation; }

        private void Update()
        {
            if (Swing > 0f)
                transform.localRotation = _rest * Quaternion.AngleAxis(Mathf.Sin(Time.time * DegreesPerSecond + _phase) * Swing, Axis);
            else
                transform.localRotation = transform.localRotation * Quaternion.AngleAxis(DegreesPerSecond * Time.deltaTime, Axis);
        }
    }
}
