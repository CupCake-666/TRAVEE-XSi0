using System.Collections;
using Travee.Activity;
using UnityEngine;

namespace Travee.TicTacToe.VR
{
    /// <summary>
    /// Exercitiul in context clinic: terapeutul alege parametrii si apasa „Start Game” / „Stop Game” in
    /// platforma web. Intre Start si Stop se joaca meciuri unul dupa altul; fiecare meci terminat este trimis
    /// platformei ca o sesiune de joc (GameSessionOutputData) si apare ca notita in „Activity Notes”.
    /// </summary>
    public class ClinicalUseController : GameManagerBase
    {
        [SerializeField, Tooltip("Panoul de final al exercitiului (din pachetul TRAVEE). Optional.")]
        FinishExercisePanelsController _finishExercisePanelsController;

        [SerializeField, Min(0f), Tooltip("Cate secunde ramane rezultatul pe ecran inainte de meciul urmator.")]
        float pauseBetweenMatches = 4f;

        InputData _inputData;
        readonly SessionTally _tally = new SessionTally();
        bool _playing;
        Coroutine _next;

        public void Init(InputData inputData)
        {
            _inputData = inputData;
            XSi0GameLink.Apply(_inputData, atStart: true);
            var game = XSi0GameLink.Game;
            if (game != null)
            {
                game.Controller.MatchEnded -= OnMatchEnded;
                game.Controller.MatchEnded += OnMatchEnded;
                game.Controller.StopMatch();            // ascunde meniul; asteptam „Start Game”
            }
            _eventsManager.EventName = "onNoGameIsPlaying";
        }

        public void UpdateGame(InputData inputData)
        {
            // Nivelul nou se aplica de la meciul urmator; peisajul si partea personajului imediat.
            _inputData = inputData;
            XSi0GameLink.Apply(_inputData, atStart: false);
        }

        public void StartGame()
        {
            if (_inputData == null)
            {
                Debug.LogWarning("[TRAVEE] „Start Game” a venit înainte de parametrii exercițiului (OnInit); îl ignor.");
                return;
            }
            if (_finishExercisePanelsController != null) _finishExercisePanelsController.Hide();
            XSi0GameLink.SetBoardVisible(true);
            _playing = true;
            _tally.Reset();
            _timerController.StartTimer();
            _eventsManager.EventName = "onGameIsPlaying";
            _outputDataController.SendNoteInformation(
                $"Start sesiune de joc. Nivel {(int)_inputData.Level}, mâna " +
                (_inputData.BothHands ? "oricare." : _inputData.AffectedSide == Core.AffectedSide.Left ? "stângă." : "dreaptă."));
            StartMatch();
        }

        public void StopGame()
        {
            if (!_playing) return;
            _playing = false;
            if (_next != null) StopCoroutine(_next);
            var game = XSi0GameLink.Game;
            if (game != null) game.Controller.StopMatch();      // un meci neterminat nu intra in rezultat
            _timerController.StopTimer();
            _eventsManager.EventName = "onNoGameIsPlaying";
            if (_finishExercisePanelsController != null)
            {
                _finishExercisePanelsController.SetText(FinishExercisePanelType.PANEL_TYPE_CLINICAL_USE,
                    _tally.FinishText("Gata, jocul s-a încheiat!"));
                _finishExercisePanelsController.Show(FinishExercisePanelType.PANEL_TYPE_CLINICAL_USE);
                XSi0GameLink.SetBoardVisible(false);
            }
            _outputDataController.SendNoteInformation(
                "Stop sesiune de joc. Durată: " + _timerController.GameDuration.ToString("m' min 's' sec'") + ".");
        }

        void StartMatch()
        {
            var game = XSi0GameLink.Game;
            if (game != null) game.Controller.StartMatch(_inputData.Level);
        }

        void OnMatchEnded(MatchReport report)
        {
            _outputDataController.PushGameSession(SessionReports.ToOutput(report, _inputData.BodySide));
            _outputDataController.SendNoteInformation(SessionReports.Note(report));
            _tally.Add(report);
            if (_playing) _next = StartCoroutine(NextMatchAfterPause());
        }

        IEnumerator NextMatchAfterPause()
        {
            yield return new WaitForSeconds(pauseBetweenMatches);
            if (_playing) StartMatch();
        }
    }
}
