using System;
using System.Collections.Generic;
using Travee.TicTacToe.Core;
using Travee.TicTacToe.World;
using UnityEngine;

namespace Travee.TicTacToe.VR
{
    /// <summary>
    /// Alegerea unei casute in VR prin atingerea tablei cu mana urmarita de casca. Conteaza ORICE parte a mainii:
    /// varful unui deget, palma, pumnul sau incheietura (toate articulatiile mainii, date de OVRSkeleton). Asa
    /// pot juca si pacientii care isi misca bratul si mana, dar nu si degetele.
    ///
    /// Doar mana aleasa de terapeut (parametrul „Mână” = mana afectata) poate alege. Pasii:
    /// - mana se apropie de tabla (sub <see cref="hoverDistance"/>): casuta din dreptul ei se coloreaza galben;
    /// - mana atinge casuta (sub <see cref="touchDistance"/> de fata ei, sau a trecut putin prin tabla) si ramane
    ///   pe ea <see cref="dwellTime"/> secunde: casuta e aleasa;
    /// - pentru urmatoarea alegere mana trebuie intai sa se ridice de pe tabla (nu se aleg casute „din mers”).
    /// Daca mana atinge mai multe casute deodata (de exemplu palma intre doua), castiga cea in care mana a
    /// intrat cel mai adanc.
    /// </summary>
    public class HandTouchInput : MonoBehaviour, ICellInputSource
    {
        [SerializeField, Tooltip("Mâna cu care se joacă (o setează platforma din parametrul „Mână”).")]
        AffectedSide hand = AffectedSide.Left;

        [SerializeField, Tooltip("Se joacă cu oricare mână (parametrul „Mână” = Oricare). Atunci „Hand” e ignorat.")]
        bool bothHands;

        [SerializeField, Range(0.005f, 0.06f), Tooltip("Cât de aproape de fața căsuței (metri) trebuie să ajungă mâna " +
            "ca să conteze atingerea. Articulațiile sunt în interiorul mâinii, deci nu 0: ~2–3 cm.")]
        float touchDistance = 0.025f;

        [SerializeField, Range(0.03f, 0.3f), Tooltip("De la ce distanță (metri) se colorează căsuța spre care se " +
            "apropie mâna.")]
        float hoverDistance = 0.12f;

        [SerializeField, Range(0.02f, 0.4f), Tooltip("Cât poate trece mâna prin tablă (metri) și să conteze încă " +
            "atingerea. Tabla nu oprește mâna, deci pacientul poate împinge prin ea.")]
        float maxDepth = 0.15f;

        [SerializeField, Range(0f, 1f), Tooltip("Câte secunde trebuie să stea mâna pe căsuță ca să fie aleasă. " +
            "Mai mult = mai greu de ales din greșeală, mai lent.")]
        float dwellTime = 0.2f;

        public event Action<int> CellSelected;

        public bool InputEnabled
        {
            get => inputEnabled;
            set
            {
                inputEnabled = value;
                if (!value) ResetTouch();
            }
        }

        /// <summary>Mana cu care se joaca. Cealalta mana e ignorata.</summary>
        public AffectedSide Hand
        {
            get => hand;
            set => hand = value;
        }

        /// <summary>Oricare mana poate atinge casutele (parametrul „Mână” = Oricare).</summary>
        public bool BothHands
        {
            get => bothHands;
            set => bothHands = value;
        }

        bool inputEnabled;
        Board3DView board;
        OVRSkeleton[] skeletons = Array.Empty<OVRSkeleton>();
        readonly List<Vector3> points = new List<Vector3>(32);
        int dwellCell = -1;
        float dwell;
        bool mustLift;          // dupa o alegere: mana trebuie ridicata de pe tabla

        void Start()
        {
            var game = FindAnyObjectByType<TicTacToeBootstrap>();
            if (game == null || game.Controller == null || game.Board == null)
            {
                Debug.LogWarning("[TRAVEE] Atingerea cu mâna: nu găsesc jocul 3D (tabla) în scenă.");
                enabled = false;
                return;
            }
            board = game.Board;
            hand = game.Controller.AffectedSide;
            game.Controller.AddInputSource(this);
        }

        void Update()
        {
            points.Clear();
            if (bothHands)
            {
                AddPoints(FindSkeleton(AffectedSide.Left));
                AddPoints(FindSkeleton(AffectedSide.Right));
            }
            else AddPoints(FindSkeleton(hand));
            Process(points, Time.deltaTime);
        }

        void AddPoints(OVRSkeleton skeleton)
        {
            if (skeleton != null && skeleton.IsInitialized && skeleton.IsDataValid && skeleton.Bones != null)
                foreach (var bone in skeleton.Bones)
                    if (bone != null && bone.Transform != null) points.Add(bone.Transform.position);
        }

        /// <summary>
        /// Un pas al atingerii, pentru pozitiile date ale articulatiilor mainii. Public pentru teste (in editor,
        /// fara casca, mana se simuleaza dand direct punctele).
        /// </summary>
        public void Process(IReadOnlyList<Vector3> handPoints, float deltaTime)
        {
            if (board == null) return;
            if (!inputEnabled)
            {
                board.SetExternalHover(-1);
                // Si in afara randului pacientului urmarim daca a ridicat mana, ca sa poata alege din nou.
                if (mustLift && !AnyTouch(handPoints)) mustLift = false;
                return;
            }

            int touched = -1, hovering = -1;
            float touchedDepth = float.MaxValue, hoverDepth = float.MaxValue;
            bool anyTouch = false;
            foreach (var point in handPoints)
            {
                if (!board.TryGetCell(point, out int cell, out float distance)) continue;
                if (distance < -maxDepth || distance > hoverDistance) continue;
                if (distance <= touchDistance) anyTouch = true;
                if (!board.IsCellFree(cell)) continue;
                if (distance < hoverDepth) { hoverDepth = distance; hovering = cell; }
                if (distance <= touchDistance && distance < touchedDepth) { touchedDepth = distance; touched = cell; }
            }

            if (mustLift)
            {
                board.SetExternalHover(-1);
                if (!anyTouch) mustLift = false;
                return;
            }

            board.SetExternalHover(hovering);
            if (touched < 0)
            {
                dwellCell = -1;
                dwell = 0f;
                return;
            }

            if (touched != dwellCell)
            {
                dwellCell = touched;
                dwell = 0f;
            }
            dwell += deltaTime;
            if (dwell < dwellTime) return;

            int chosen = dwellCell;
            ResetTouch();
            mustLift = true;
            CellSelected?.Invoke(chosen);
        }

        bool AnyTouch(IReadOnlyList<Vector3> handPoints)
        {
            foreach (var point in handPoints)
                if (board.TryGetCell(point, out _, out float distance) && distance <= touchDistance && distance >= -maxDepth)
                    return true;
            return false;
        }

        void ResetTouch()
        {
            dwellCell = -1;
            dwell = 0f;
            if (board != null) board.SetExternalHover(-1);
        }

        /// <summary>Scheletul mainii cerute (OVRHandPrefab din OVRCameraRig: ManaStanga / ManaDreapta).</summary>
        OVRSkeleton FindSkeleton(AffectedSide side)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (var skeleton in skeletons)
                {
                    if (skeleton == null) continue;
                    var type = skeleton.GetSkeletonType();
                    if (side == AffectedSide.Left ? IsLeft(type) : IsRight(type)) return skeleton;
                }
                // Prima data (sau daca mainile s-au schimbat) le cautam din nou, dar cel mult o data pe secunda.
                if (pass > 0 || Time.unscaledTime < nextSearch) break;
                nextSearch = Time.unscaledTime + 1f;
                skeletons = FindObjectsByType<OVRSkeleton>(FindObjectsSortMode.None);
            }
            return null;
        }

        float nextSearch;

        static bool IsLeft(OVRSkeleton.SkeletonType type) =>
            type == OVRSkeleton.SkeletonType.HandLeft || type == OVRSkeleton.SkeletonType.XRHandLeft;

        static bool IsRight(OVRSkeleton.SkeletonType type) =>
            type == OVRSkeleton.SkeletonType.HandRight || type == OVRSkeleton.SkeletonType.XRHandRight;
    }
}
