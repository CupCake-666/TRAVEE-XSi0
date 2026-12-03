using System.Collections;
using Travee.Activity;
using UnityEngine;

namespace Travee.TicTacToe.VR
{
    /// <summary>
    /// Exercitiul acasa, fara terapeut: parametrii vin din prescriptie. O iteratie inseamna IterationCount
    /// meciuri jucate unul dupa altul; la final apare panoul pachetului TRAVEE, din care pacientul alege (cu
    /// privirea) sa continue cu o noua iteratie sau sa iasa.
    /// </summary>
    public class HomeUseController : GameManagerBase
    {
        [SerializeField, Tooltip("Panoul de final al exercitiului (din pachetul TRAVEE).")]
        FinishExercisePanelsController _finishExercisePanelsController;

        [SerializeField, Min(0f), Tooltip("Cate secunde ramane rezultatul pe ecran inainte de meciul urmator.")]
        float pauseBetweenMatches = 4f;

        InputData _inputData;
        int _matchesPlayed;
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
            }
            StartIteration();
        }

        public void StartIteration()
        {
            if (_inputData == null)
            {
                Debug.LogWarning("[TRAVEE] „Continuă” a venit înainte de parametrii exercițiului (OnInitHomeUse); îl ignor.");
                return;
            }
            if (_finishExercisePanelsController != null) _finishExercisePanelsController.Hide();
            XSi0GameLink.SetBoardVisible(true);
            _matchesPlayed = 0;
            _tally.Reset();
            _playing = true;
            _timerController.StartTimer();
            StartMatch();
        }

        /// <summary>Pacientul a parasit exercitiul in timpul lui (butonul de iesire, cu privirea).</summary>
        public void StopGame()
        {
            Finish(showPanel: false);
            ExitGame();
        }

        public void ExitGame()
        {
            SessionContainerBase.Current?.OnStop();
        }

        void StartMatch()
        {
            var game = XSi0GameLink.Game;
            if (game != null) game.Controller.StartMatch(_inputData.Level);
        }

        void OnMatchEnded(MatchReport report)
        {
            _outputDataController.PushGameSession(SessionReports.ToOutput(report, _inputData.BodySide));
            _matchesPlayed++;
            _tally.Add(report);
            if (_matchesPlayed >= Mathf.Max(1, _inputData.IterationCount))
            {
                // Iteratia s-a terminat. Platforma numara iteratiile doar daca e anuntata.
                SessionContainerBase.Current?.OnIterationCompleted();
                _next = StartCoroutine(FinishAfterPause());
            }
            else if (_playing)
            {
                _next = StartCoroutine(NextMatchAfterPause());
            }
        }

        IEnumerator NextMatchAfterPause()
        {
            yield return new WaitForSeconds(pauseBetweenMatches);
            if (_playing) StartMatch();
        }

        IEnumerator FinishAfterPause()
        {
            yield return new WaitForSeconds(pauseBetweenMatches);
            Finish(showPanel: true);
        }

        void Finish(bool showPanel)
        {
            _playing = false;
            if (_next != null) StopCoroutine(_next);
            var game = XSi0GameLink.Game;
            if (game != null) game.Controller.StopMatch();
            _timerController.StopTimer();
            if (showPanel && _finishExercisePanelsController != null)
            {
                _finishExercisePanelsController.SetText(FinishExercisePanelType.PANEL_TYPE_HOME_USE,
                    _tally.FinishText("Bravo, ai terminat!"));
                _finishExercisePanelsController.Show(FinishExercisePanelType.PANEL_TYPE_HOME_USE);
                XSi0GameLink.SetBoardVisible(false);
            }
        }
    }
}
