using System;
using Travee.Activity;
using Travee.TicTacToe.Characters;
using Travee.TicTacToe.Core;
using Travee.TicTacToe.World;

namespace Travee.TicTacToe.VR
{
    /// <summary>
    /// Parametrii jocului, asa cum ii trimite platforma TRAVEE (alesi de terapeut). Numele campurilor trebuie sa
    /// fie exact numele parametrilor din XSi0Parameters.json. Platforma accepta doar int, bool si liste (pentru
    /// o lista se primeste indexul optiunii alese).
    /// </summary>
    [Serializable]
    public class InputData
    {
        /// <summary>
        /// Mana cu care se face exercitiul (parametru standard TRAVEE) = mana afectata din joc. Pe langa stanga si
        /// dreapta, optiunea 2 = oricare mana (BODY_SIDE_BOTH).
        /// </summary>
        public BodySide BodySide;

        /// <summary>Doar acasa: cate meciuri formeaza o iteratie a exercitiului.</summary>
        public int IterationCount = 1;

        /// <summary>Lista: 0..3 = nivelurile 1..4 ale AI-ului.</summary>
        public int Nivel;

        /// <summary>Lista: 0 = aleatoriu, 1 = padure, 2 = munte noaptea, 3 = plaja.</summary>
        public int Peisaj;

        /// <summary>Inaltimea centrului tablei fata de podea, in centimetri.</summary>
        public int InaltimeTabla = 120;

        /// <summary>Distanta tablei fata de pacient, in centimetri.</summary>
        public int DistantaTabla = 45;

        public DifficultyLevel Level => (DifficultyLevel)Math.Max(1, Math.Min(4, Nivel + 1));

        /// <summary>Se poate juca cu oricare mana.</summary>
        public bool BothHands => BodySide == BodySide.BODY_SIDE_ANY || (int)BodySide == 2;

        /// <summary>
        /// Mana afectata din joc. Cu „oricare mana” nu exista una anume: personajul sta in dreapta, iar mutarile
        /// „pe partea afectata” din rezultat se numara pe coloana din dreapta.
        /// </summary>
        public AffectedSide AffectedSide => BodySide == BodySide.BODY_SIDE_LEFT ? AffectedSide.Left : AffectedSide.Right;

        public const int RandomTheme = 0;

        static readonly int ThemeCount = Enum.GetValues(typeof(WorldTheme)).Length;

        /// <summary>Peisajul ales; pentru „aleatoriu” intoarce <paramref name="current"/>, ca sa nu se schimbe singur.</summary>
        public WorldTheme Theme(WorldTheme current) =>
            Peisaj == RandomTheme ? current : (WorldTheme)Math.Max(0, Math.Min(ThemeCount - 1, Peisaj - 1));

        /// <summary>Un peisaj la intamplare.</summary>
        public static WorldTheme RandomWorldTheme() => (WorldTheme)UnityEngine.Random.Range(0, ThemeCount);

        /// <summary>Personajul sta mereu pe partea mainii afectate.</summary>
        public OpponentPlacement Placement => OpponentPlacement.AffectedSide;
    }

    /// <summary>
    /// Rezultatul unui meci, trimis platformei TRAVEE (se adauga in lista GameSessions a rezultatului).
    /// Momentele de inceput si sfarsit si mana folosita sunt in clasa de baza.
    /// </summary>
    [Serializable]
    public class GameSessionOutputData : GameSessionOutputDataBase
    {
        public int Nivel;                       // 1..4
        public bool PacientCastigat;
        public bool Remiza;
        public bool AICastigat;
        public bool PacientaIncepe;             // a castigat aruncarea monedei (joaca cu X)
        public int MutariPacient;
        public int MutariPeParteaAfectata;      // mutari ale pacientului in coloana de pe partea mainii afectate
        public int TimpMediuReactieMs;          // timpul mediu de gandire al pacientului
    }

    /// <summary>Transforma raportul unui meci din joc in rezultatul cerut de platforma.</summary>
    public static class SessionReports
    {
        public static GameSessionOutputData ToOutput(MatchReport report, BodySide bodySide)
        {
            return new GameSessionOutputData
            {
                StartTime = report.StartUtc,
                FinishTime = report.EndUtc,
                BodySide = bodySide.ToString(),
                Nivel = (int)report.Level,
                PacientCastigat = report.Outcome == MatchOutcome.PatientWin,
                Remiza = report.Outcome == MatchOutcome.Draw,
                AICastigat = report.Outcome == MatchOutcome.AIWin,
                PacientaIncepe = report.PatientStarted,
                MutariPacient = report.PatientMoves,
                MutariPeParteaAfectata = report.PatientMovesOnAffectedSide,
                TimpMediuReactieMs = report.AverageReactionMs,
            };
        }

        /// <summary>Text scurt pentru „Activity Notes” din platforma web.</summary>
        public static string Note(MatchReport report)
        {
            string result = report.Outcome == MatchOutcome.PatientWin ? "pacientul a câștigat"
                : report.Outcome == MatchOutcome.Draw ? "remiză" : "AI-ul a câștigat";
            return $"Meci terminat (nivel {(int)report.Level}): {result}. Mutări pacient: {report.PatientMoves}, " +
                   $"pe partea afectată: {report.PatientMovesOnAffectedSide}. Timp mediu de reacție: {report.AverageReactionMs} ms.";
        }
    }

    /// <summary>
    /// Socoteala meciurilor dintr-o sesiune (clinic: intre Start si Stop Game; acasa: o iteratie), pentru textul de
    /// pe panoul de final al pachetului TRAVEE. Fara el, panoul arata textul implicit al pachetului.
    /// </summary>
    public class SessionTally
    {
        public int Played, Won, Draws, Lost;

        public void Reset() => Played = Won = Draws = Lost = 0;

        public void Add(MatchReport report)
        {
            Played++;
            switch (report.Outcome)
            {
                case Core.MatchOutcome.PatientWin: Won++; break;
                case Core.MatchOutcome.Draw: Draws++; break;
                default: Lost++; break;
            }
        }

        /// <summary>Textul panoului de final: titlul, apoi „Meciuri: 3 · Câștigate: 2 · Remize: 1 · Pierdute: 0”.</summary>
        public string FinishText(string title)
        {
            if (Played == 0) return title;
            // Doua randuri: panoul pachetului e ingust; cifrele mai mici (TextMeshPro: <size>).
            return $"{title}\n<size=70%>Meciuri: {Played} · Câștigate: {Won} · Remize: {Draws} · Pierdute: {Lost}</size>";
        }
    }
}
