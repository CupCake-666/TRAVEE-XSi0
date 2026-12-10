using System;
using Travee.TicTacToe.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Travee.TicTacToe.UI
{
    /// <summary>
    /// Ecranul din timpul meciului: nivelul, cine e X si cine e 0, al cui e randul, butonul „Meniu”.
    /// In 2D contine si tabla; in 3D e transparent si are doar textele.
    /// </summary>
    public sealed class GameScreen : MonoBehaviour
    {
        [Header("Legături spre obiectele din scenă")]
        [SerializeField] Text header;
        [SerializeField] Text playerInfo;
        [SerializeField] Text status;
        [SerializeField] Button menuButton;

        bool wired;

        public BoardView Board { get; private set; }

        public event Action MenuRequested;

        /// <param name="withBoard">false in 3D: tabla e un obiect din lume, ecranul are doar textele si e transparent.</param>
        public static GameScreen Create(Transform parent, bool withBoard = true)
        {
            var root = UIFactory.Panel("GameScreen", parent, withBoard ? Theme.Background : Color.clear);
            root.rectTransform.Stretch();
            root.raycastTarget = withBoard; // in 3D click-urile trebuie sa treaca spre tabla din lume
            var screen = root.gameObject.AddComponent<GameScreen>();
            screen.Build(withBoard);
            screen.Wire();
            return screen;
        }

        void Build(bool withBoard)
        {
            // Textele de aici sunt doar exemple, ca sa ai ce vedea in editor; jocul le inlocuieste la pornire.
            header = UIFactory.Label("Header", transform, Texts.LevelName(DifficultyLevel.Level1), 48, Theme.Text, FontStyle.Bold);
            playerInfo = UIFactory.Label("PlayerInfo", transform, "Tu: X     AI: 0", 38, Theme.TextMuted);
            status = UIFactory.Label("Status", transform, "Rândul tău – alege o căsuță", 46, Theme.Text, FontStyle.Bold);

            if (withBoard)
            {
                header.rectTransform.Centered(new Vector2(0, 470), new Vector2(1200, 70));
                playerInfo.rectTransform.Centered(new Vector2(0, 405), new Vector2(1200, 60));
                status.rectTransform.Centered(new Vector2(0, -440), new Vector2(1400, 70));
                Board = BoardView.Create(transform, new Vector2(0, -20), 700);
            }
            else
            {
                // 3D: textele stau in dreapta-sus, ca sa nu acopere personajul sau tabla.
                var corner = new Vector2(1, 1);
                foreach (var label in new[] { header, playerInfo, status }) label.alignment = TextAnchor.MiddleRight;
                header.rectTransform.Place(corner, new Vector2(-380, -60), new Vector2(700, 70));
                playerInfo.rectTransform.Place(corner, new Vector2(-380, -120), new Vector2(700, 60));
                status.rectTransform.Place(corner, new Vector2(-380, -190), new Vector2(700, 70));

                // Un card semi-opac in spatele textelor: altfel nu se citesc peste peisaj (mai ales noaptea).
                var infoCard = UIFactory.Panel("InfoCard", transform, Theme.Card);
                infoCard.rectTransform.Place(corner, new Vector2(-380, -125), new Vector2(740, 230));
                infoCard.raycastTarget = false;
                infoCard.transform.SetAsFirstSibling();     // primul copil = desenat sub celelalte

                // Indiciul de control sta in stanga-jos, ca sa nu se suprapuna cu tabla.
                var hintCard = UIFactory.Panel("HintCard", transform, Theme.Card);
                hintCard.rectTransform.Place(new Vector2(0, 0), new Vector2(470, 50), new Vector2(900, 60));
                hintCard.raycastTarget = false;
                var hint = UIFactory.Label("LookHint", hintCard.transform,
                    "Click dreapta + mouse: privește în jur   •   Space: înainte", 28, Theme.TextMuted);
                hint.rectTransform.Stretch();
            }

            menuButton = UIFactory.Button("Menu", transform, "Meniu", 34, Theme.ButtonSecondary, Theme.Text);
            ((RectTransform)menuButton.transform).Place(new Vector2(0, 1), new Vector2(130, -60), new Vector2(200, 80));
        }

        void Awake() => Wire();

        /// <summary>Leaga butonul de logica (se reface la fiecare pornire; a doua apelare nu mai face nimic).</summary>
        public void Wire()
        {
            if (wired || menuButton == null) return;
            wired = true;
            UIFactory.OnClick(menuButton, () => MenuRequested?.Invoke());
        }

        /// <summary>Marimea ecranului de joc in VR (unitati de Canvas): un panou mic, langa tabla.</summary>
        public static readonly Vector2 PanelSize = new Vector2(740, 240);

        /// <summary>
        /// Aranjarea pentru VR: ecranul devine un panou mic (<see cref="PanelSize"/>), asezat langa coltul de sus al
        /// tablei, ca textele din coltul ecranului pe desktop. Fara fundal (ca pe desktop), fara butonul „Meniu” si
        /// fara indiciul pentru mouse.
        /// </summary>
        public void LayoutForPanel()
        {
            UIFactory.Hide(menuButton);
            UIFactory.Hide(transform.Find("HintCard"));
            UIFactory.Detach((RectTransform)transform, PanelSize);

            var card = transform.Find("InfoCard") as RectTransform;
            if (card != null)
            {
                card.Stretch();
                var image = card.GetComponent<Image>();
                if (image != null) image.color = new Color(image.color.r, image.color.g, image.color.b, 0f);
            }

            float width = PanelSize.x - 20f;
            // Ca la moneda: texte albe cu contur, ca sa se citeasca fara card peste peisaj.
            foreach (var label in new[] { header, playerInfo, status })
            {
                label.alignment = TextAnchor.MiddleCenter;
                UIFactory.ReadableOverScene(label);
            }
            header.fontSize = 48;
            header.rectTransform.Centered(new Vector2(0, 80), new Vector2(width, 70));
            playerInfo.fontSize = 40;
            playerInfo.rectTransform.Centered(new Vector2(0, 10), new Vector2(width, 60));
            status.fontSize = 50;
            status.rectTransform.Centered(new Vector2(0, -70), new Vector2(width, 80));
        }

        /// <summary>Marimea ecranului de joc in VR cand arata doar al cui e randul (deasupra tablei).</summary>
        public static readonly Vector2 TurnBannerSize = new Vector2(900, 110);

        bool turnOnly;

        /// <summary>
        /// VR: ecranul arata doar al cui e randul („Rândul tău” / „Rândul adversarului”), intr-un singur rand,
        /// deasupra tablei (il aseaza VRInfoPanel). Nivelul si cine e X / 0 nu mai apar, ca sa nu distraga.
        /// </summary>
        public void UseTurnBanner()
        {
            turnOnly = true;
            UIFactory.Hide(header);
            UIFactory.Hide(playerInfo);
            UIFactory.Hide(menuButton);
            UIFactory.Hide(transform.Find("HintCard"));
            UIFactory.Hide(transform.Find("InfoCard"));
            UIFactory.Detach((RectTransform)transform, TurnBannerSize);
            status.alignment = TextAnchor.MiddleCenter;
            UIFactory.ReadableOverScene(status);
            status.fontSize = 56;
            status.rectTransform.Stretch();
        }

        /// <summary>Al cui e randul: textul lung pe desktop, scurt in VR (<see cref="UseTurnBanner"/>).</summary>
        public void SetTurn(bool patientTurn)
        {
            if (turnOnly) status.text = patientTurn ? "Rândul tău" : "Rândul adversarului";
            else status.text = patientTurn ? "Rândul tău – alege o căsuță" : "AI-ul se gândește…";
        }

        public void Setup(DifficultyLevel level)
        {
            header.text = Texts.LevelName(level);
            playerInfo.text = "";
            status.text = "";
        }

        public void SetPlayers(Mark patientMark)
        {
            playerInfo.text = $"Tu: {patientMark.Symbol()}     AI: {patientMark.Opponent().Symbol()}";
        }

        public void SetStatus(string text) => status.text = text;
    }
}
