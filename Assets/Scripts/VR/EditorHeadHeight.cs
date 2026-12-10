using Travee.TicTacToe.World;
using UnityEngine;

namespace Travee.TicTacToe.VR
{
    /// <summary>
    /// Pe OVRCameraRig. Locul lui OVRCameraRig in scena = locul ochilor pacientului: sistemul TRAVEE de recentrare
    /// (PatientRecenterSystem, la pornirea scenei, automat si la comanda „Recenter Patient” din platforma) muta
    /// rig-ul astfel incat ochii pacientului sa ajunga exact acolo, privind in directia rig-ului. De aceea rig-ul
    /// sta la inaltimea ochilor unui pacient asezat (1,2 m), cu fata spre tabla (+Z), iar noi nu mai mutam nimic
    /// pe casca – altfel ne-am bate cu recentrarea TRAVEE (ochii ajungeau la nivelul podelei).
    ///
    /// Componenta doar verifica asezarea: daca rig-ul a ramas la podea (scena veche), il ridica la inaltimea ochilor
    /// in Awake, inainte ca sistemul TRAVEE sa-i retina pozitia initiala.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [RequireComponent(typeof(OVRCameraRig))]
    public class EditorHeadHeight : MonoBehaviour
    {
        [SerializeField, Tooltip("Înălțimea ochilor pacientului în scenă (metri). Tabla și personajul sunt așezate față de ea.")]
        float eyeHeight = Room3D.EyeHeight;

        void Awake()
        {
            var position = transform.position;
            if (position.y < 0.3f)
            {
                Debug.LogWarning($"[TRAVEE] OVRCameraRig era la podea (y = {position.y:0.00} m); îl ridic la înălțimea ochilor, {eyeHeight:0.00} m.");
                transform.position = new Vector3(position.x, eyeHeight, position.z);
            }

            var rig = GetComponent<OVRCameraRig>();
            if (rig != null && rig.trackingSpace != null)
            {
                rig.trackingSpace.localPosition = Vector3.zero;
                rig.trackingSpace.localRotation = Quaternion.identity;
            }
        }
    }
}
