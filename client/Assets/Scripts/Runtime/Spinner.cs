using UnityEngine;

namespace CastleWars.Client
{
    /// <summary>
    /// Turns the moving parts of the Blender-built estate halls (tools/build_estate.py): windmill sails, the sawmill's
    /// water wheel and the mine hoist (children named Spin_Disc_*, turned about their thinnest axis) and the quarry
    /// crane's boom (Spin_Up_*, swung slowly back and forth about the vertical); t88u adds Spin_Flag_* (flags swinging about
    /// their pole), Spin_Turn_* (steady turn about the vertical) and Spin_Sway_* (signs, banners and lanterns rocking on a hinge).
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
                var up = t.parent != null ? t.InverseTransformDirection(t.parent.up) : Vector3.up;
                if (t.name.StartsWith("Spin_Up"))
                {
                    s.Axis = up;
                    s.Swing = 35f; s.DegreesPerSecond = 0.35f;
                }
                else if (t.name.StartsWith("Spin_Flag"))
                {
                    // t88u: a cloth flag swinging about its pole
                    s.Axis = up; s.Swing = 16f; s.DegreesPerSecond = 2.1f;
                }
                else if (t.name.StartsWith("Spin_Turn"))
                {
                    // t88u: turning steadily about the vertical (the academy's armillary sphere, the drill ground's quintain)
                    s.Axis = up; s.DegreesPerSecond = t.name.Contains("Quintain") ? 55f : 24f;
                }
                else if (t.name.StartsWith("Spin_Sway") && mf != null && mf.sharedMesh != null)
                {
                    // t88u: signs, banners, linen and lanterns rocking about their hinge (the wider horizontal axis)
                    var size = mf.sharedMesh.bounds.size;
                    s.Axis = size.x >= size.z ? Vector3.right : Vector3.forward;
                    s.Swing = t.name.Contains("Horse") ? 7f : t.name.Contains("Scale") ? 5f : 9f;
                    s.DegreesPerSecond = t.name.Contains("Horse") ? 0.9f : 1.5f;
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
