using System;
using System.Collections;
using System.Collections.Generic;
using Travee.TicTacToe.Audio;
using Travee.TicTacToe.Core;
using Travee.TicTacToe.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Travee.TicTacToe.World
{
    /// <summary>Marcheaza un collider ca fiind casuta cu indexul dat.</summary>
    public sealed class BoardCell : MonoBehaviour
    {
        public int Index;
    }

    /// <summary>
    /// Tabla 3D care pluteste in fata pacientului. Este si sursa de input pentru mouse: o raza din camera
    /// prin cursor (raycast) gaseste casuta. In VR, aceleasi collidere vor fi atinse de mana.
    /// Tabla e semi-transparenta tot timpul (implicit) sau doar cand personajul vine in spatele ei
    /// (<see cref="SetSeeThrough"/>); se alege din Inspector, pe obiectul „Tabla”.
    /// </summary>
    public sealed class Board3DView : MonoBehaviour, IBoardView, ICellInputSource
    {
        const float BoardSize = 0.48f;    // metri
        const float Gap = 0.012f;
        const float TileHeight = 0.012f;
        const float FadeSpeed = 3f;       // cat de repede se schimba transparenta (alpha pe secunda)
        const float PlateHeight = 0.02f;  // grosimea placii de sub casute
        const float TargetPulse = 6f;     // viteza pulsatiei casutei alese de AI

        static readonly Color BaseColor = new Color(0.24f, 0.20f, 0.17f);
        static readonly Color TileColor = new Color(0.96f, 0.93f, 0.86f);
        static readonly Color HoverColor = new Color(1.00f, 0.86f, 0.55f);
        static readonly Color TargetColor = new Color(0.93f, 0.20f, 0.18f);   // casuta aleasa de AI

        readonly Renderer[] tiles = new Renderer[Board.CellCount];
        readonly Transform[] pieces = new Transform[Board.CellCount];
        readonly bool[] highlighted = new bool[Board.CellCount];
        readonly List<Material> fadeMaterials = new List<Material>();
        Material tileMaterial, hoverMaterial, winMaterial, targetMaterial;
        Camera cam;
        Mesh torus;
        int hovered = -1;
        int externalHover = -1;     // casuta evidentiata de o alta sursa (mana in VR)
        int aiTarget = -1;
        float alpha = 1f, targetAlpha = 1f;

        [Header("Transparenta")]
        [SerializeField, Tooltip("Bifat: tabla e transparentă pe tot parcursul jocului. Debifat: doar cât timp personajul e în spatele ei.")]
        bool alwaysSeeThrough = true;
        [SerializeField, Range(0.05f, 1f), Tooltip("Cât de opacă e tabla când e transparentă (1 = deloc transparentă).")]
        float seeThroughAlpha = 0.3f;

        public event Action<int> CellSelected;

        public bool InputEnabled { get; set; }

        /// <summary>Pozitia din lume a centrului casutei (personajul isi duce mana acolo).</summary>
        public Vector3 CellWorldPosition(int cell) =>
            tiles[cell].transform.position + transform.up * (TileHeight / 2f);

        /// <summary>
        /// Punctul de pe SPATELE tablei din dreptul casutei: acolo atinge personajul, care sta in spatele ei.
        /// (lossyScale = scala din lume; tabla e marita cu Room3D.BoardScale.)
        /// </summary>
        public Vector3 CellBackPosition(int cell) =>
            tiles[cell].transform.position - transform.up * ((PlateHeight + TileHeight / 2f) * transform.lossyScale.y);

        /// <summary>
        /// Casuta din dreptul unui punct din lume (de exemplu o articulatie a mainii, in VR) si cat de departe e
        /// punctul de fata casutelor, in metri: pozitiv = in fata tablei (spre pacient), negativ = a trecut prin ea.
        /// Spatiile dintre casute sunt impartite intre vecine, ca sa nu existe „zone moarte”. False = punctul nu e
        /// in dreptul tablei.
        /// </summary>
        public bool TryGetCell(Vector3 worldPoint, out int cell, out float distanceInFront)
        {
            cell = -1;
            distanceInFront = 0f;
            var p = transform.InverseTransformPoint(worldPoint);
            const float half = BoardSize / 2f;
            if (Mathf.Abs(p.x) > half || Mathf.Abs(p.z) > half) return false;

            float step = (BoardSize - Gap * 4f) / Board.Size + Gap;   // latura casutei + un spatiu
            int column = Mathf.Clamp(Mathf.FloorToInt((p.x + half - Gap / 2f) / step), 0, Board.Size - 1);
            int row = Mathf.Clamp(Mathf.FloorToInt((half - Gap / 2f - p.z) / step), 0, Board.Size - 1);
            cell = row * Board.Size + column;
            distanceInFront = (p.y - (PlateHeight + TileHeight)) * transform.lossyScale.y;
            return true;
        }

        /// <summary>Mijlocul marginii de sus a tablei, in lume (deasupra ei sta panoul cu textele, in VR).</summary>
        public Vector3 TopEdgeCenter => transform.TransformPoint(new Vector3(0f, PlateHeight + TileHeight, BoardSize / 2f));

        /// <summary>True daca pe casuta nu e inca nicio piesa.</summary>
        public bool IsCellFree(int cell) => cell >= 0 && cell < Board.CellCount && pieces[cell] == null;

        /// <summary>
        /// Evidentiaza (galben, ca hover-ul mouse-ului) casuta de care se apropie mana pacientului. -1 = niciuna.
        /// Are efect doar cat e randul pacientului si doar pe o casuta libera.
        /// </summary>
        public void SetExternalHover(int cell) => externalHover = cell;

        /// <param name="seeThroughTemplate">
        /// Material URP Lit transparent (creat de meniul TRAVEE). Fara el, tabla ramane opaca.
        /// </param>
        public static Board3DView Create(Transform parent, Vector3 position, Quaternion rotation, Camera camera,
            Material seeThroughTemplate)
        {
            var root = WorldFactory.Group("Board3D", parent, position);
            root.localRotation = rotation;
            var view = root.gameObject.AddComponent<Board3DView>();
            view.Init(camera, seeThroughTemplate);
            return view;
        }

        /// <summary>
        /// Construieste placa si casutele sub acest obiect. Se apeleaza o data, la pornire. Daca tabla e un
        /// obiect pus in scena („Tabla”), pozitia, rotatia si marimea ei sunt cele din Transform-ul lui.
        /// </summary>
        public void Init(Camera camera, Material seeThroughTemplate)
        {
            cam = camera;
            Build(seeThroughTemplate);

            // Daca e transparenta tot timpul, pornim direct asa (fara trecerea treptata de la opac).
            alpha = targetAlpha = alwaysSeeThrough ? seeThroughAlpha : 1f;
            ApplyAlpha();
        }

        /// <summary>
        /// In editor tabla nu are inca obiecte (se construiesc la pornire), asa ca o desenam ca „gizmo”: placa
        /// si cele noua casute, exact unde vor fi in joc. Gizmo-urile se vad doar in fereastra Scene.
        /// </summary>
        void OnDrawGizmos()
        {
            if (Application.isPlaying) return;
            Gizmos.matrix = transform.localToWorldMatrix;       // desenam in coordonatele tablei
            float a = alwaysSeeThrough ? seeThroughAlpha : 1f;   // la fel de transparenta ca in joc
            Gizmos.color = new Color(BaseColor.r, BaseColor.g, BaseColor.b, a);
            Gizmos.DrawCube(new Vector3(0f, PlateHeight / 2f, 0f), new Vector3(BoardSize, PlateHeight, BoardSize));
            Gizmos.color = new Color(TileColor.r, TileColor.g, TileColor.b, a);
            float cell = (BoardSize - Gap * 4f) / Board.Size;
            for (int i = 0; i < Board.CellCount; i++)
            {
                float x = -BoardSize / 2f + Gap + cell / 2f + Board.Column(i) * (cell + Gap);
                float z = BoardSize / 2f - Gap - cell / 2f - Board.Row(i) * (cell + Gap);
                Gizmos.DrawCube(new Vector3(x, PlateHeight + TileHeight / 2f, z), new Vector3(cell, TileHeight, cell));
            }
        }

        void Build(Material template)
        {
            torus = WorldFactory.Torus(0.045f, 0.013f);

            // Placa (render queue 3000) se deseneaza inaintea casutelor (3001), ca sa nu le acopere cand e transparenta.
            var baseMaterial = BoardMaterial(template, BaseColor, 3000);
            tileMaterial = BoardMaterial(template, TileColor, 3001);
            // Casuta de sub cursor si linia castigatoare raman opace: pe o tabla transparenta trebuie sa se vada clar.
            hoverMaterial = BoardMaterial(template, HoverColor, 3001, fades: false);
            winMaterial = BoardMaterial(template, Theme.CellWin, 3001, fades: false);
            // Casuta AI-ului nu urmeaza transparenta tablei: culoarea si alpha ei pulseaza separat (UpdateTarget).
            targetMaterial = BoardMaterial(template, TargetColor, 3001, fades: false);

            // Spatiile dintre casute lasa sa se vada placa inchisa la culoare: arata ca liniile grilei.
            var plate = WorldFactory.Box("Base", transform, new Vector3(0, PlateHeight / 2f, 0), new Vector3(BoardSize, PlateHeight, BoardSize), BaseColor);
            plate.GetComponent<Renderer>().sharedMaterial = baseMaterial;

            float cell = (BoardSize - Gap * 4f) / Board.Size;
            for (int i = 0; i < Board.CellCount; i++)
            {
                // Coloana 0 = stanga pacientului (-X); randul 0 = sus / cel mai departe de pacient (+Z), ca in 2D.
                float x = -BoardSize / 2f + Gap + cell / 2f + Board.Column(i) * (cell + Gap);
                float z = BoardSize / 2f - Gap - cell / 2f - Board.Row(i) * (cell + Gap);

                var tile = WorldFactory.Box($"Cell_{i}", transform, new Vector3(x, PlateHeight + TileHeight / 2f, z),
                    new Vector3(cell, TileHeight, cell), TileColor, keepCollider: true);
                tile.AddComponent<BoardCell>().Index = i;
                tiles[i] = tile.GetComponent<Renderer>();
                tiles[i].sharedMaterial = tileMaterial;
            }
        }

        /// <summary>Material propriu al tablei (nu cel partajat din WorldFactory), ca sa-i putem schimba transparenta.</summary>
        Material BoardMaterial(Material template, Color color, int renderQueue, bool fades = true)
        {
            var material = new Material(template != null ? template : WorldFactory.Material(color)) { color = color };
            if (template != null)
            {
                material.renderQueue = renderQueue;
                if (fades) fadeMaterials.Add(material);
            }
            return material;
        }

        /// <summary>Tabla devine semi-transparenta (true) sau revine opaca (false), treptat.</summary>
        public void SetSeeThrough(bool seeThrough) =>
            targetAlpha = seeThrough || alwaysSeeThrough ? seeThroughAlpha : 1f;   // transparenta tot timpul: ramane asa

        /// <summary>
        /// Marcheaza casuta pe care urmeaza sa o aleaga AI-ul cu un glow rosu care pulseaza
        /// (echivalentul hover-ului galben al pacientului). -1 = niciuna. Se sterge singur cand apare piesa.
        /// </summary>
        public void SetAITarget(int cell)
        {
            if (cell == aiTarget) return;
            int previous = aiTarget;
            aiTarget = cell;
            if (previous >= 0) RefreshTile(previous);
            if (aiTarget >= 0) RefreshTile(aiTarget);
        }

        void Update()
        {
            UpdateFade();
            UpdateTarget();

            // Mana (in VR) are prioritate fata de mouse: in editor mouse-ul poate sta oriunde peste joc.
            int cell = -1;
            if (InputEnabled) cell = IsCellFree(externalHover) ? externalHover : CellUnderPointer();
            SetHovered(cell);

            if (cell >= 0 && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                CellSelected?.Invoke(cell);
        }

        void UpdateFade()
        {
            if (Mathf.Approximately(alpha, targetAlpha)) return;
            alpha = Mathf.MoveTowards(alpha, targetAlpha, FadeSpeed * Time.deltaTime);
            ApplyAlpha();
        }

        /// <summary>Pune transparenta curenta pe toate materialele tablei care o urmeaza.</summary>
        void ApplyAlpha()
        {
            foreach (var material in fadeMaterials)
            {
                var c = material.color;
                c.a = alpha;
                material.color = c;
            }
        }

        /// <summary>Pulsatia casutei AI-ului: culoarea trece intre rosu deschis si rosu, iar alpha intre 0,55 si 0,95.</summary>
        void UpdateTarget()
        {
            if (aiTarget < 0) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * TargetPulse);
            var color = Color.Lerp(Color.Lerp(TileColor, TargetColor, 0.6f), TargetColor, pulse);
            color.a = Mathf.Lerp(0.55f, 0.95f, pulse);
            targetMaterial.color = color;
        }

        int CellUnderPointer()
        {
            if (cam == null || Mouse.current == null) return -1;
            // Cu o casca pornita (si in Meta XR Simulator, unde mouse-ul misca privirea) se joaca doar cu mana.
            if (UnityEngine.XR.XRSettings.isDeviceActive) return -1;
            // Daca mouse-ul e peste un element de UI (butonul "Meniu" etc.), nu selectam prin el.
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return -1;

            var ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
            if (!Physics.Raycast(ray, out var hit, 10f)) return -1;
            var boardCell = hit.collider.GetComponent<BoardCell>();
            if (boardCell == null || pieces[boardCell.Index] != null) return -1; // ocupata: fara hover
            return boardCell.Index;
        }

        void SetHovered(int cell)
        {
            if (cell == hovered) return;
            if (hovered >= 0) RefreshTile(hovered);
            hovered = cell;
            if (hovered < 0) return;
            tiles[hovered].sharedMaterial = hoverMaterial;
            Sfx.Play(Sound.Hover, 0.5f);
        }

        void RefreshTile(int cell)
        {
            if (cell == aiTarget) tiles[cell].sharedMaterial = targetMaterial;
            else tiles[cell].sharedMaterial = highlighted[cell] ? winMaterial : tileMaterial;
        }

        public void ResetBoard()
        {
            hovered = -1;
            aiTarget = -1;
            for (int i = 0; i < Board.CellCount; i++)
            {
                if (pieces[i] != null) Destroy(pieces[i].gameObject);
                pieces[i] = null;
                highlighted[i] = false;
                RefreshTile(i);
            }
        }

        public void SetMark(int cell, Mark mark)
        {
            SetHovered(-1);
            if (cell == aiTarget) SetAITarget(-1);
            var piece = mark == Mark.X ? CreateX() : CreateO();
            piece.SetParent(transform, false);
            piece.localPosition = tiles[cell].transform.localPosition + Vector3.up * (TileHeight / 2f + 0.012f);
            pieces[cell] = piece;
            StartCoroutine(DropIn(piece));
        }

        public void HighlightLine(int[] line)
        {
            if (line == null) return;
            foreach (int cell in line)
            {
                highlighted[cell] = true;
                RefreshTile(cell);
            }
        }

        Transform CreateX()
        {
            var x = WorldFactory.Group("X", transform, Vector3.zero);
            var size = new Vector3(0.12f, 0.022f, 0.028f);
            WorldFactory.Box("Bar1", x, Vector3.zero, size, Theme.X).transform.localRotation = Quaternion.Euler(0, 45, 0);
            WorldFactory.Box("Bar2", x, Vector3.zero, size, Theme.X).transform.localRotation = Quaternion.Euler(0, -45, 0);
            return x;
        }

        Transform CreateO()
        {
            var o = new GameObject("O");
            o.AddComponent<MeshFilter>().sharedMesh = torus;
            o.AddComponent<MeshRenderer>().sharedMaterial = WorldFactory.Material(Theme.O);
            return o.transform;
        }

        /// <summary>Piesa cade putin de deasupra tablei si „sare” la marimea finala (ease-out-back, ca in 2D).</summary>
        static IEnumerator DropIn(Transform piece)
        {
            const float duration = 0.3f;
            var end = piece.localPosition;
            var start = end + Vector3.up * 0.08f;
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                if (piece == null) yield break;     // tabla a fost resetata intre timp
                float k = t / duration;
                float scale = Mathf.LerpUnclamped(0.3f, 1f, 1f + 2.7f * Mathf.Pow(k - 1f, 3) + 1.7f * Mathf.Pow(k - 1f, 2));
                piece.localScale = Vector3.one * scale;
                piece.localPosition = Vector3.Lerp(start, end, 1f - (1f - k) * (1f - k));
                yield return null;
            }
            if (piece == null) yield break;
            piece.localScale = Vector3.one;
            piece.localPosition = end;
        }
    }
}
