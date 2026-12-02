using Travee.TicTacToe.World;
using UnityEngine;

namespace Travee.TicTacToe.VR
{
    /// <summary>
    /// Pe OVRCameraRig. Fara casca (de exemplu Play in editor), capul ar sta la nivelul podelei (originea
    /// urmaririi), iar scena s-ar vedea de jos, de sub sol. In acest caz ridicam „TrackingSpace” la inaltimea
    /// ochilor unui pacient asezat. Pe casca nu face nimic: inaltimea o da urmarirea capului.
    /// </summary>
    [RequireComponent(typeof(OVRCameraRig))]
    public class EditorHeadHeight : MonoBehaviour
    {
        [SerializeField, Tooltip("Înălțimea ochilor (metri) când nu e conectată nicio cască.")]
        float eyeHeight = Room3D.EyeHeight;

        void Start()
        {
            if (OVRManager.isHmdPresent) return;
            var rig = GetComponent<OVRCameraRig>();
            if (rig.trackingSpace != null)
                rig.trackingSpace.localPosition = new Vector3(0f, eyeHeight, 0f);
        }
    }
}
