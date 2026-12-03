using System.Collections;
using UnityEngine;

namespace Travee.TicTacToe.VR
{
    /// <summary>
    /// Modul de proba fara platforma, pentru o casca pe care jocul a fost instalat direct (fara aplicatia
    /// TraveeMDM sau inainte ca jocul sa fie adaugat in platforma TRAVEE). Acolo nu vin nici parametrii, nici
    /// „Start Game”, asa ca jocul ar astepta la nesfarsit. Daca dupa <see cref="waitSeconds"/> secunde platforma
    /// nu a pornit exercitiul, il pornim noi, cu parametrii de mai jos, iar meciurile se joaca unul dupa altul.
    ///
    /// Merge DOAR in build-urile de dezvoltare („Development Build”, de exemplu cel facut din meniul
    /// TRAVEE > Build .apk de probă). In build-ul pentru platforma (fara Development Build) nu face nimic, iar in
    /// editor jocul il porneste Control Panel-ul.
    /// </summary>
    [RequireComponent(typeof(SessionContainer))]
    public class StandaloneTestMode : MonoBehaviour
    {
        [SerializeField, Min(1f), Tooltip("Câte secunde așteaptă jocul platforma înainte să pornească singur.")]
        float waitSeconds = 5f;

        [SerializeField, TextArea(2, 6), Tooltip("Parametrii cu care pornește jocul în modul de probă, ca de la platformă " +
            "(numele din XSi0Parameters.json). BodySide: 0 = stânga, 1 = dreapta. Nivel: 0–3. Peisaj: 0 pădure, " +
            "1 munte, 2 plajă. PartePersonaj: 0 partea afectată, 1 partea sănătoasă. Tabla: în cm.")]
        string inputJson = "{\"BodySide\":\"0\",\"Nivel\":\"0\",\"Peisaj\":\"0\",\"PartePersonaj\":\"0\"," +
                           "\"InaltimeTabla\":\"120\",\"DistantaTabla\":\"60\"}";

        IEnumerator Start()
        {
            if (Application.isEditor || !Debug.isDebugBuild) yield break;

            var container = GetComponent<SessionContainer>();
            yield return new WaitForSecondsRealtime(waitSeconds);
            if (container.IsInitialized) yield break;       // a pornit platforma: nu ne amestecam

            Debug.LogWarning("[TRAVEE] Modul de probă: platforma nu a pornit exercițiul în " + waitSeconds +
                             " s; îl pornesc cu parametrii de probă.");
            container.OnInit(inputJson);
            yield return null;
            container.OnCustomEvent("startgame");
        }
    }
}
