using Travee.TicTacToe.World;
using UnityEngine;
using UnityEngine.XR;

namespace Travee.TicTacToe.VR
{
    /// <summary>
    /// Pe OVRCameraRig. Fara casca (de exemplu Play in editor), capul ar sta la nivelul podelei (originea
    /// urmaririi), iar scena s-ar vedea de jos, de sub sol. Cat timp nu ruleaza nicio casca, ridicam
    /// „TrackingSpace” la inaltimea ochilor unui pacient asezat. Cand casca porneste (pe Quest, dupa cateva
    /// cadre; in Meta XR Simulator, dupa cateva secunde) il punem inapoi la 0: inaltimea o da urmarirea capului.
    /// Verificarea se face la fiecare cadru, pentru ca la pornire casca nu e inca activa in primele cadre.
    /// </summary>
    [RequireComponent(typeof(OVRCameraRig))]
    public class EditorHeadHeight : MonoBehaviour
    {
        [SerializeField, Tooltip("Înălțimea ochilor (metri) cât timp nu rulează nicio cască.")]
        float eyeHeight = Room3D.EyeHeight;

        OVRCameraRig rig;

        void Awake() => rig = GetComponent<OVRCameraRig>();

        void Update()
        {
            if (rig == null || rig.trackingSpace == null) return;
            bool headset = XRSettings.isDeviceActive;
            var wanted = headset ? Vector3.zero : new Vector3(0f, eyeHeight, 0f);
            if (rig.trackingSpace.localPosition != wanted) rig.trackingSpace.localPosition = wanted;
        }
    }
}
