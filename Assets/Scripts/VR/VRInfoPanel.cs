using Travee.TicTacToe.UI;
using Travee.TicTacToe.World;
using UnityEngine;

namespace Travee.TicTacToe.VR
{
    /// <summary>In ce parte a tablei stau panourile cu textele (cel de joc si cel de rezultat).</summary>
    public enum InfoPanelSide
    {
        /// <summary>In partea opusa personajului, ca sa nu-l acopere (daca nu e personaj: dreapta).</summary>
        OppositeCharacter,
        Right,
        Left,
    }

    /// <summary>
    /// Pe Canvas-ul interfetei („Interfata”) din scena VR. In casca nu exista „ecran”, asa ca fiecare ecran al
    /// jocului devine un panou in lume, asezat ca pe desktop:
    /// - textele jocului (nivelul, cine e X si 0, al cui e randul): langa coltul de sus al tablei;
    /// - rezultatul: langa tabla, la mijloc;
    /// - aruncarea monedei: ca pe desktop, „pe tot ecranul”: un panou care umple tot campul vizual si sta lipit de
    ///   privire (se misca odata cu capul), apoi dispare dupa aruncare.
    /// Panourile urmeaza tabla (daca terapeutul ii schimba inaltimea sau distanta) si sunt mereu intoarse spre
    /// capul pacientului. Aranjarea textelor o face meniul „TRAVEE > Creează scena VR (Quest)”; aici e pozitia.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    public class VRInfoPanel : MonoBehaviour
    {
        [SerializeField, Tooltip("În ce parte a tablei stau textele jocului și rezultatul.")]
        InfoPanelSide side = InfoPanelSide.OppositeCharacter;

        [SerializeField, Range(0f, 0.3f), Tooltip("Spațiul dintre marginea tablei și panouri (metri).")]
        float gap = 0.04f;

        [SerializeField, Range(-0.3f, 0.5f), Tooltip("Cât stau panourile laterale în spatele tablei (metri).")]
        float behindBoard = 0.05f;

        [SerializeField, Range(0.5f, 5f), Tooltip("Lățimea ecranului cu moneda (metri). Trebuie să depășească câmpul " +
            "vizual al căștii, ca să fie „pe tot ecranul”, ca pe desktop.")]
        float coinScreenWidth = 2.6f;

        [SerializeField, Range(0.2f, 1.5f), Tooltip("La ce distanță de ochi stă ecranul cu moneda (metri). Se mișcă " +
            "odată cu capul, deci rămâne mereu în fața privirii.")]
        float coinDistance = 0.6f;

        Board3DView board;
        Transform opponent;
        Camera head;
        RectTransform gameScreen, resultScreen, coinScreen;

        void Start()
        {
            var game = FindAnyObjectByType<TicTacToeBootstrap>();
            if (game != null)
            {
                board = game.Board;
                if (game.Opponent != null) opponent = game.Opponent.transform;
            }
            head = Camera.main;
            var canvas = GetComponent<Canvas>();
            if (canvas.worldCamera == null) canvas.worldCamera = head;

            gameScreen = Find<GameScreen>();
            resultScreen = Find<ResultScreen>();
            coinScreen = Find<CoinFlipScreen>();
            DrawOnTop(coinScreen);
        }

        /// <summary>
        /// Ecranul monedei acopera tot, ca pe desktop. Tabla e transparenta si s-ar desena peste el (obiectele
        /// transparente se deseneaza dupa interfata), asa ca elementele lui primesc un material desenat ultimul.
        /// </summary>
        static void DrawOnTop(RectTransform screen)
        {
            if (screen == null) return;
            var material = new Material(Canvas.GetDefaultCanvasMaterial()) { renderQueue = 3500 };
            material.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            foreach (var graphic in screen.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                graphic.material = material;
        }

        RectTransform Find<T>() where T : Component
        {
            var screen = GetComponentInChildren<T>(true);
            return screen != null ? (RectTransform)screen.transform : null;
        }

        void LateUpdate()
        {
            if (board == null) return;
            if (head == null) head = Camera.main;
            var eye = head != null ? head.transform.position : board.transform.position - Vector3.forward;

            var center = board.transform.position;
            var forward = center - eye;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            var right = Vector3.Cross(Vector3.up, forward);
            float boardHalf = Vector3.Distance(board.TopEdgeCenter, center);     // tabla e patrata
            float sign = SideSign(right);

            if (gameScreen != null)
            {
                // Langa coltul de sus al tablei, cu marginea de sus la nivelul marginii de sus a tablei.
                var size = SizeInMeters(gameScreen);
                Place(gameScreen, eye, center + right * sign * (boardHalf + gap + size.x / 2f)
                                       + Vector3.up * (boardHalf - size.y / 2f) + forward * behindBoard);
            }

            if (resultScreen != null)
            {
                var size = SizeInMeters(resultScreen);
                Place(resultScreen, eye, center + right * sign * (boardHalf + gap + size.x / 2f) + forward * behindBoard);
            }

            if (coinScreen != null && coinScreen.gameObject.activeInHierarchy)
            {
                // Ecranul monedei: aceeasi aranjare ca pe desktop, marit cat sa aiba latimea ceruta, si tinut in fata
                // privirii (ca un ecran prins de casca), ca sa acopere tot ce se vede, oriunde s-ar uita pacientul.
                float unit = transform.lossyScale.x;
                float width = coinScreen.rect.width * unit;
                if (width > 1e-4f) coinScreen.localScale = Vector3.one * (coinScreenWidth / width);
                if (head != null)
                {
                    var view = head.transform;
                    coinScreen.SetPositionAndRotation(view.position + view.forward * coinDistance, view.rotation);
                }
                else Place(coinScreen, eye, center);
            }
        }

        /// <summary>+1 = dreapta pacientului, -1 = stanga.</summary>
        float SideSign(Vector3 right)
        {
            switch (side)
            {
                case InfoPanelSide.Right: return 1f;
                case InfoPanelSide.Left: return -1f;
                default:
                    if (opponent == null) return 1f;
                    return Vector3.Dot(opponent.position - board.transform.position, right) > 0f ? -1f : 1f;
            }
        }

        static Vector2 SizeInMeters(RectTransform rt) =>
            new Vector2(rt.rect.width * rt.lossyScale.x, rt.rect.height * rt.lossyScale.y);

        /// <summary>Pune panoul in pozitia data, intors spre ochi (un Canvas in lume se citeste din fata cand
        /// „inainte”-le lui arata dinspre cel care priveste).</summary>
        static void Place(RectTransform panel, Vector3 eye, Vector3 position)
        {
            panel.position = position;
            var look = position - eye;
            if (look.sqrMagnitude > 1e-6f) panel.rotation = Quaternion.LookRotation(look, Vector3.up);
        }
    }
}
