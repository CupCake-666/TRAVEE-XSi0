using System;
using UnityEngine;
using UnityEngine.UI;

namespace Travee.TicTacToe.UI
{
    /// <summary>Ecranul de la sfarsitul meciului: rezultatul, „Joaca din nou” si „Alege alt nivel”.</summary>
    public sealed class ResultScreen : MonoBehaviour
    {
        [Header("Legături spre obiectele din scenă")]
        [SerializeField] Text title;
        [SerializeField] Text message;
        [SerializeField] Button againButton;
        [SerializeField] Button menuButton;

        [SerializeField, Tooltip("Bifat (în VR): titlul rămâne alb, cu contur, ca celelalte texte; nu primește culoarea rezultatului.")]
        bool whiteTitle;

        bool wired;

        public event Action PlayAgainRequested;
        public event Action MenuRequested;

        /// <param name="overScene">3D: rezultatul e un card in dreapta, ca tabla (cu linia castigatoare) si personajul sa ramana vizibile.</param>
        public static ResultScreen Create(Transform parent, bool overScene = false)
        {
            // Radacina ramane tinta de raycast (chiar transparenta), ca sa blocheze click-urile spre tabla.
            var root = UIFactory.Panel("ResultScreen", parent, overScene ? Color.clear : Theme.Overlay);
            root.rectTransform.Stretch();
            var screen = root.gameObject.AddComponent<ResultScreen>();
            if (overScene)
            {
                var card = UIFactory.Panel("Card", root.transform, Theme.Card);
                card.rectTransform.Place(new Vector2(1f, 0.5f), new Vector2(-320, -130), new Vector2(580, 560));
                screen.Build(card.transform, compact: true);
            }
            else
            {
                screen.Build(root.transform, compact: false);
            }
            screen.Wire();
            return screen;
        }

        void Build(Transform container, bool compact)
        {
            // Textele de aici sunt doar exemple pentru editor; jocul le inlocuieste (vezi Show).
            // compact (3D): un card ingust, cu textele si butoanele unul sub altul.
            title = UIFactory.Label("Title", container, "Felicitări, ai câștigat!", compact ? 50 : 90, Theme.X, FontStyle.Bold);
            title.rectTransform.Centered(new Vector2(0, compact ? 190 : 200), compact ? new Vector2(540, 140) : new Vector2(1400, 110));

            message = UIFactory.Label("Message", container, "Ai jucat excelent.", compact ? 30 : 44, Theme.TextMuted);
            message.rectTransform.Centered(new Vector2(0, compact ? 60 : 70), compact ? new Vector2(520, 120) : new Vector2(1300, 110));

            againButton = UIFactory.Button("PlayAgain", container, "Joacă din nou", compact ? 40 : 46, Theme.Button, Theme.ButtonText);
            ((RectTransform)againButton.transform).Centered(compact ? new Vector2(0, -80) : new Vector2(0, -120),
                compact ? new Vector2(500, 100) : new Vector2(620, 110));

            menuButton = UIFactory.Button("Menu", container, "Alege alt nivel", compact ? 34 : 40, Theme.ButtonSecondary, Theme.Text);
            ((RectTransform)menuButton.transform).Centered(compact ? new Vector2(0, -200) : new Vector2(0, -260),
                compact ? new Vector2(500, 90) : new Vector2(620, 100));
        }

        void Awake() => Wire();

        /// <summary>Leaga butoanele de logica (se reface la fiecare pornire; a doua apelare nu mai face nimic).</summary>
        public void Wire()
        {
            if (wired || againButton == null) return;
            wired = true;
            UIFactory.OnClick(againButton, () => PlayAgainRequested?.Invoke());
            UIFactory.OnClick(menuButton, () => MenuRequested?.Invoke());
        }

        /// <summary>Marimea ecranului de rezultat in VR (unitati de Canvas): un panou langa tabla.</summary>
        public static readonly Vector2 PanelSize = new Vector2(800, 380);

        /// <summary>
        /// Aranjarea pentru VR: ecranul devine un panou (<see cref="PanelSize"/>) langa tabla, ca cardul din dreapta
        /// pe desktop. Fara fundal si fara butoane (in VR meciurile le porneste platforma, nu pacientul).
        /// </summary>
        public void LayoutForPanel()
        {
            UIFactory.Hide(againButton);
            UIFactory.Hide(menuButton);
            UIFactory.Detach((RectTransform)transform, PanelSize);

            var card = transform.Find("Card") as RectTransform;
            if (card != null)
            {
                card.Stretch();
                var image = card.GetComponent<Image>();
                if (image != null) image.color = new Color(image.color.r, image.color.g, image.color.b, 0f);
            }

            float width = PanelSize.x - 20f;
            // Ca la moneda: texte albe cu contur, ca sa se citeasca fara card peste peisaj.
            whiteTitle = true;
            UIFactory.ReadableOverScene(title);
            UIFactory.ReadableOverScene(message);
            title.fontSize = 60;
            title.rectTransform.Centered(new Vector2(0, 70), new Vector2(width, 200));
            message.fontSize = 38;
            message.rectTransform.Centered(new Vector2(0, -120), new Vector2(width, 120));
        }

        public void Show(string titleText, string messageText, Color titleColor)
        {
            title.text = titleText;
            title.color = whiteTitle ? Color.white : titleColor;
            message.text = messageText;
            gameObject.SetActive(true);
        }
    }
}
