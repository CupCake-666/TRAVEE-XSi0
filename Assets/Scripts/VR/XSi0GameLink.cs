using Travee.TicTacToe.Core;
using UnityEngine;

namespace Travee.TicTacToe.VR
{
    /// <summary>
    /// Legatura dintre parametrii platformei TRAVEE si joc: aplica nivelul, mana, peisajul (si cel aleatoriu),
    /// pozitia tablei si partea personajului (mereu partea mainii afectate). Folosit si de controllerul clinic, si de cel de acasa.
    /// </summary>
    public static class XSi0GameLink
    {
        /// <summary>Jocul din scena (componenta TicTacToeBootstrap pune totul la pornire).</summary>
        static int lastPeisaj = -1;

        public static TicTacToeBootstrap Game => Object.FindAnyObjectByType<TicTacToeBootstrap>();

        /// <summary>
        /// Aplica parametrii primiti. <paramref name="atStart"/> = la pornirea exercitiului: atunci se aplica si
        /// cei care nu se pot schimba in timpul jocului (pozitia tablei).
        /// </summary>
        public static void Apply(InputData input, bool atStart)
        {
            var game = Game;
            if (game == null || game.Controller == null)
            {
                Debug.LogWarning("[TRAVEE] Nu gasesc jocul in scena (TicTacToeBootstrap); parametrii nu au fost aplicati.");
                return;
            }

            var controller = game.Controller;
            controller.ExternallyDriven = true;            // platforma porneste meciurile, nu meniul
            controller.SetAffectedSide(input.AffectedSide);
            // Doar mana aleasa de terapeut poate atinge casutele.
            var touch = Object.FindAnyObjectByType<HandTouchInput>();
            if (touch != null)
            {
                touch.Hand = input.AffectedSide;
                touch.BothHands = input.BothHands;   // „Oricare”: atinge cu oricare mana
            }

            if (game.Room != null)
            {
                // „Aleatoriu”: un peisaj la intamplare la pornire si cand terapeutul il alege din nou; altfel ramane.
                bool pickRandom = input.Peisaj == InputData.RandomTheme && (atStart || lastPeisaj != InputData.RandomTheme);
                var theme = pickRandom ? InputData.RandomWorldTheme() : input.Theme(game.Room.Theme);
                if (game.Room.Theme != theme) game.Room.SetTheme(theme);
            }
            lastPeisaj = input.Peisaj;

            if (game.Opponent != null)
                game.Opponent.SetPlacement(input.Placement, input.AffectedSide);

            if (atStart && game.Room != null && game.Board != null)
            {
                var position = new Vector3(
                    game.Board.transform.position.x,
                    Mathf.Clamp(input.InaltimeTabla, 60, 160) / 100f,
                    Mathf.Clamp(input.DistantaTabla, 30, 120) / 100f);
                if ((position - game.Board.transform.position).sqrMagnitude > 1e-6f)
                {
                    game.Room.MoveBoard(game.Board, position);
                    if (game.Opponent != null) game.Opponent.AdaptToBoard();
                }
            }
        }

        public static DifficultyLevel Level(InputData input) => input.Level;

        /// <summary>
        /// Ascunde tabla (si piesele) cat timp e afisat panoul de final al pachetului TRAVEE: panoul sta putin in
        /// spatele tablei, iar piesele s-ar vedea peste el. Tabla revine la meciul urmator.
        /// </summary>
        public static void SetBoardVisible(bool visible)
        {
            var game = Game;
            if (game != null && game.Board != null && game.Board.gameObject.activeSelf != visible)
                game.Board.gameObject.SetActive(visible);
        }
    }
}
