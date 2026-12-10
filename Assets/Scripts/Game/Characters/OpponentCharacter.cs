using System;
using System.Collections;
using System.Collections.Generic;
using Travee.TicTacToe.Audio;
using Travee.TicTacToe.Core;
using Travee.TicTacToe.World;
using UnityEngine;
using A = Travee.TicTacToe.Characters.OpponentAnimations;

namespace Travee.TicTacToe.Characters
{
    /// <summary>Unde sta personajul cand asteapta.</summary>
    public enum OpponentPlacement
    {
        AffectedSide,   // pe partea afectata: pacientul e incurajat sa intoarca privirea spre ea
        HealthySide,
        Left,
        Right,
    }

    /// <summary>
    /// Personajul AI. Asteapta lateral; pe randul lui vine in spatele tablei (care devine transparenta),
    /// casuta aleasa se aprinde rosu, isi duce mana pana o atinge (IK) si pune piesa, apoi se intoarce la loc.
    /// Daca pacientul se uita spre el pe randul pacientului, ii face cu mana.
    /// </summary>
    public sealed class OpponentCharacter : MonoBehaviour, IOpponentPresenter
    {
        const float Fade = 0.25f;               // secunde de tranzitie intre animatii
        const float TurnTime = 0.3f;            // secunde pentru o intoarcere
        const float MaxPlaceDuration = 1.8f;    // animatiile lungi de „pune piesa” sunt accelerate
        const float LookAroundAfter = 8f;       // daca pacientul se gandeste mult, personajul se uita in jur
        const float GazeHold = 0.4f;            // secunde de privit pana sa faca cu mana
        const float WaveCooldown = 4f;
        const float BoardClearance = 0.04f;     // metri: cat loc ramane intre fata/burta personajului si tabla
        const float CurledFingers = 0.6f;       // in animatie degetele sunt indoite: mana e mai „scurta” decat in T-pose
        const float TravelMargin = 0.03f;       // metri: rezerva fata de tabla cat timp mana e pe drum
        const float OpenHand = 1.1f;            // mana cu degetele intinse, plus o mica rezerva, fata de lungimea masurata
        const float MaxWristBend = 50f;         // grade: cat se poate indoi incheietura fata de antebrat (natural)
        const float PressSpeed = 0.25f;         // m/s: viteza cu care degetul face ultimii centimetri pana la casuta
        const float ArcOut = 0.07f;             // metri: cat se arcuieste drumul mainii in lateral, departe de corp
        const float ReachMargin = 0.03f;        // metri: rezerva peste randul de sus cand potrivim inaltimea personajului
        const float StretchTolerance = 0.05f;   // metri: cat poate lipsi pana la randul de sus fara sa ceara ceva pe care sa urce
        const float TouchGap = 0.015f;          // metri: cat de aproape de tabla se opreste degetul
        const float MaxCorrection = 0.20f;      // metri: cat poate fi mutata tinta mainii de corectia fina
        const float StepInterval = 0.45f;       // secunde intre sunetele de pasi
        const float TouchSettle = 0.35f;        // secunde cu mana tinuta pe casuta dupa ce apare piesa (corpul trece in Idle)
        const float ReleaseTime = 0.25f;        // secunde: IK-ul preda mana animatiei, la final (mana nu se mai misca)
        const float MaxPress = 0.6f;            // secunde: cat poate dura apasarea (ultimii centimetri) inainte sa apara piesa

        // Setarile de mai jos apar in Inspector cand personajul e un obiect din scena („Personaj”).
        [Header("Unde stă și cât de mare e")]
        [SerializeField, Tooltip("Pe ce parte a pacientului așteaptă.")]
        OpponentPlacement placement = OpponentPlacement.AffectedSide;
        [SerializeField, Min(0f), Tooltip("Înălțimea de bază, în metri. 0 = rămâne la scala din Transform.")]
        float height = 1.4f;
        [SerializeField, Tooltip("Dacă nu ajunge la rândul de sus al tablei, e mărit automat exact cât trebuie.")]
        bool growToReachBoard = true;
        [SerializeField, Range(0.5f, 1f), Tooltip("Cât de întins e brațul când atinge căsuța. Mai mic = stă mai aproape, cu cotul îndoit.")]
        float reach = 1f;

        [Header("Mișcare și reacții")]
        [SerializeField, Min(0.1f), Tooltip("Viteza de mers (m/s).")]
        float walkSpeed = 1f;
        [SerializeField, Min(0f), Tooltip("Câte secunde face cu mâna.")]
        float waveDuration = 2.5f;
        [SerializeField, Min(0f), Tooltip("Câte secunde stă aprinsă căsuța roșie înainte să întindă mâna.")]
        float targetPreview = 0.7f;
        [SerializeField, Range(1f, 60f), Tooltip("Cât de „drept” trebuie să se uite pacientul spre el ca să-i facă cu mâna (grade).")]
        float gazeAngle = 15f;

        [Header("Personajul pe niveluri")]
        [SerializeField, Tooltip("Modelele Mixamo (rig Humanoid) pentru nivelurile 2, 3 și 4. Nivelul 1 e modelul de bază " +
                                 "(cel din scenă). Un loc gol = la nivelul acela rămâne modelul de bază.")]
        GameObject[] levelModels = new GameObject[3];

        // Infatisarile personajului: 0 = modelul de baza (nivelul 1), 1..3 = levelModels. Cea folosita e sub acest
        // obiect (Animator-ul ei e al nostru); celelalte stau in „garderoba”, un obiect inactiv de langa el.
        int currentLook;
        float baseHeight;                       // inaltimea finala a personajului de baza (metri), dupa FitToBoard
        Transform wardrobe;
        readonly Dictionary<int, Transform> storedLooks = new Dictionary<int, Transform>();
        readonly Dictionary<int, Avatar> lookAvatars = new Dictionary<int, Avatar>();
        // Poza de baza (T-pose, din model) a fiecarei infatisari: o refacem la schimbare, ca masuratorile
        // (inaltime, brat) sa nu se faca pe ultima poza din animatie.
        readonly Dictionary<int, List<(Transform bone, Vector3 position, Quaternion rotation, Vector3 scale)>> restPoses =
            new Dictionary<int, List<(Transform, Vector3, Quaternion, Vector3)>>();

        readonly Dictionary<string, float> lengths = new Dictionary<string, float>();
        Animator animator;
        Room3D room;
        Board3DView board;
        Transform patientHead;
        Vector3 home;
        Coroutine routine;
        bool entering;
        bool atBoard;                           // e in spatele tablei (tabla e transparenta)

        // Masurile bratului drept (in metri, dupa scalare), folosite ca sa ajunga exact la casuta.
        float armLength;                        // umar → incheietura mainii
        float handLength;                       // incheietura → ultima falanga a degetului (in T-pose)
        Vector3 shoulderLocal;                  // pozitia umarului drept fata de picioarele personajului
        Transform fingertip;                    // osul ultimei falange a degetului aratator
        Transform upperArm, lowerArm;           // umarul si cotul drept (pentru incheietura si pentru cot)
        float minStandDistance;                 // cat de aproape de tabla poate veni umarul fara ca fata sa intre in ea

        readonly List<Transform> handBones = new List<Transform>();   // incheietura si toate falangele mainii drepte

        // Atingerea casutei (vezi PlacePiece si LateUpdate).
        bool touching;
        bool leaving;                           // mana se intoarce de la casuta spre corp
        float handReach;                        // 0 = mana langa corp, 1 = mana la casuta
        Vector3 handRest;                       // punctul de langa corp din care porneste si in care revine mana
        Vector3 touchPoint, plannedHandTarget;  // unde se opreste degetul; unde am calculat ca vine incheietura
        Vector3 handCorrection;                 // cu cat e mutata tinta incheieturii (= handFine + retragerea)
        Vector3 handFine;                       // corectia fina care aduce degetul pe casuta
        float handPushBack;                     // retragerea de la tabla (metri), cand un os ajunge prea aproape
        Vector3 boardNormal;                    // dinspre tabla spre personaj

        // IK: unde isi duce mana dreapta si unde se uita (valori folosite in OnAnimatorIK).
        float handWeight;
        Vector3 handTarget;
        float lookWeight;
        Vector3 lookTarget;

        public static OpponentCharacter Create(GameObject model, RuntimeAnimatorController controller, Room3D room,
            Board3DView board, OpponentPlacement placement, float reach = 1f, float targetHeight = 1.4f)
        {
            var animator = model.GetComponentInChildren<Animator>();
            if (animator == null || animator.gameObject != model)
                Debug.LogWarning("[TRAVEE] Animator-ul nu e pe rădăcina modelului; IK-ul s-ar putea să nu funcționeze.");

            var character = model.AddComponent<OpponentCharacter>();
            character.reach = Mathf.Clamp(reach, 0.5f, 1f);
            character.placement = placement;
            character.height = targetHeight;
            character.Setup(animator, controller, room, board);
            return character;
        }

        /// <summary>
        /// Porneste un personaj care exista deja in scena (obiectul „Personaj”, cu Animator si cu aceasta
        /// componenta). Setarile sunt cele din Inspector; Animator Controller-ul e cel pus pe Animator sau,
        /// daca lipseste, <paramref name="fallbackController"/>. Intoarce false daca personajul nu poate fi folosit.
        /// </summary>
        public bool Attach(RuntimeAnimatorController fallbackController, Room3D room, Board3DView board)
        {
            var anim = GetComponent<Animator>();
            var controller = anim != null && anim.runtimeAnimatorController != null
                ? anim.runtimeAnimatorController
                : fallbackController;
            if (anim == null || anim.avatar == null || controller == null)
            {
                Debug.LogWarning("[TRAVEE] Obiectul „Personaj” din scenă nu are Animator cu avatar și controller " +
                                 "(lipsește modelul Mixamo?). Jocul merge fără personaj.");
                gameObject.SetActive(false);
                return false;
            }
            Setup(anim, controller, room, board);
            return true;
        }

        void Setup(Animator anim, RuntimeAnimatorController controller, Room3D stage, Board3DView boardView)
        {
            animator = anim;
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;   // animatiile sunt In Place; deplasarea o facem din cod
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var clip in controller.animationClips) lengths[clip.name] = clip.length;

            room = stage;
            board = boardView;
            patientHead = room.Camera.transform;
            restPoses[0] = CaptureRestPose(transform);

            FitToBoard();
            home = room.OpponentHome(AffectedSide.Left);
            transform.SetPositionAndRotation(home, FacePatientFrom(home));
        }

        /// <summary>
        /// Masoara personajul si il potriveste la tabla: inaltimea de baza, bratul, marirea pana ajunge la randul
        /// de sus. Masuratorile se fac cu personajul drept (in scena poate fi rotit oricum).
        /// </summary>
        void FitToBoard()
        {
            transform.SetPositionAndRotation(new Vector3(transform.position.x, 0f, transform.position.z), Quaternion.identity);

            // Personajele nivelurilor 2–4 au exact inaltimea finala a celui de baza (dupa ce acela a fost potrivit
            // la tabla), ca toate sa arate la fel de mari si animatiile sa se vada la fel de bine.
            if (currentLook != 0 && baseHeight > 0f)
            {
                NormalizeHeight(baseHeight);
                MeasureArm(baseHeight);
                RequestStepIfNeeded();
                return;
            }

            float targetHeight = height;
            if (targetHeight > 0f) NormalizeHeight(targetHeight);
            else targetHeight = MeasuredHeight();
            MeasureArm(targetHeight);
            if (growToReachBoard) GrowToReach(targetHeight);
            RequestStepIfNeeded();
            if (currentLook == 0) baseHeight = MeasuredHeight();
        }

        /// <summary>
        /// Tabla a fost mutata (ex. terapeutul a schimbat inaltimea ei din platforma TRAVEE): personajul se
        /// masoara din nou, se potriveste la noua inaltime si revine la locul lui.
        /// </summary>
        public void AdaptToBoard()
        {
            Run(null);
            board.SetAITarget(-1);
            FitToBoard();
            transform.SetPositionAndRotation(home, FacePatientFrom(home));
            Play(A.Idle, 0f);
        }

        /// <summary>Schimba partea pe care asteapta (ex. din platforma TRAVEE) si merge acolo.</summary>
        public void SetPlacement(OpponentPlacement newPlacement, AffectedSide affectedSide)
        {
            placement = newPlacement;
            OnAffectedSideChanged(affectedSide);
        }

        /// <summary>Modelele Mixamo au inaltimi diferite: il scalam la o inaltime potrivita.</summary>
        void NormalizeHeight(float targetHeight)
        {
            float current = MeasuredHeight();
            if (current > 0.01f) transform.localScale *= targetHeight / current;
        }

        /// <summary>Inaltimea actuala a modelului, din „cutia” care il incadreaza.</summary>
        float MeasuredHeight()
        {
            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return 0f;
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return bounds.size.y;
        }

        /// <summary>
        /// Masoara bratul drept pe scheletul modelului (acum e in poza de baza, T-pose): distantele dintre
        /// oasele umar → cot → incheietura → varful degetului mijlociu. Cu ele calculam unde trebuie sa stea
        /// personajul ca sa ajunga cu degetele exact pe casuta, indiferent de modelul folosit.
        /// </summary>
        void MeasureArm(float height)
        {
            handBones.Clear();          // (se poate apela a doua oara, dupa ce personajul a fost marit)
            var upper = Bone(HumanBodyBones.RightUpperArm);
            var lower = Bone(HumanBodyBones.RightLowerArm);
            var hand = Bone(HumanBodyBones.RightHand);
            // Cat iese corpul (nasul, burta) in fata umerilor: din „cutia” modelului. Personajul nu are voie
            // sa se apropie de tabla mai mult de atat, altfel fata i-ar trece prin ea.
            float front = 0.15f * height;
            var renderers = GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                front = Vector3.Dot(bounds.max - transform.position, transform.forward);
            }

            if (upper == null || lower == null || hand == null)
            {
                // Model fara rig Humanoid: proportii medii ale corpului.
                armLength = 0.33f * height;
                handLength = 0.10f * height;
                shoulderLocal = new Vector3(0.11f * height, 0.82f * height, 0f);
                minStandDistance = front + BoardClearance;
                return;
            }

            armLength = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            fingertip = Bone(HumanBodyBones.RightIndexDistal) ?? Bone(HumanBodyBones.RightMiddleDistal);
            // Toate oasele mainii drepte: in enum, de la RightThumbProximal la RightLittleDistal sunt la rand.
            handBones.Add(hand);
            upperArm = upper;
            lowerArm = lower;
            for (var bone = HumanBodyBones.RightThumbProximal; bone <= HumanBodyBones.RightLittleDistal; bone++)
            {
                var transformOfBone = Bone(bone);
                if (transformOfBone != null) handBones.Add(transformOfBone);
            }
            handLength = fingertip != null ? Vector3.Distance(hand.position, fingertip.position) : armLength * 0.3f;
            shoulderLocal = Quaternion.Inverse(transform.rotation) * (upper.position - transform.position);
            minStandDistance = front - shoulderLocal.z + BoardClearance;
        }

        /// <summary>Cat de sus ajunge cu mana, masurat de la umar, cand sta cat se poate de aproape de tabla.</summary>
        float ReachUp()
        {
            float distance = MaxTouchDistance;
            return Mathf.Sqrt(Mathf.Max(distance * distance - minStandDistance * minStandDistance, 0f));
        }

        /// <summary>
        /// Daca personajul e prea scund ca sa ajunga la randul de sus al tablei, il marim exact cat e nevoie.
        /// Toate masurile lui (inaltimea umarului, bratul, mana) cresc proportional cu scala, deci factorul
        /// necesar se afla dintr-o singura impartire: inaltimea de atins / inaltimea pana la care ajunge acum.
        /// </summary>
        void GrowToReach(float height)
        {
            float top = board.CellBackPosition(0).y + ReachMargin;
            float factor = top / (shoulderLocal.y + ReachUp());
            if (factor <= 1.001f) return;

            transform.localScale *= factor;
            MeasureArm(height * factor);        // oasele s-au mutat: masuram din nou
            Debug.Log($"[TRAVEE] Personajul a fost mărit la {height * factor:F2} m ca să ajungă la rândul de sus al tablei.");
        }

        /// <summary>Distanta umar → casuta la care personajul atinge comod: bratul intins „reach” + mana (degete indoite).</summary>
        float TouchDistance => armLength * reach + handLength * CurledFingers;

        /// <summary>Cat ajunge cel mult: bratul intins de tot, cu degetele intinse (asa atinge casutele de sus).</summary>
        float MaxTouchDistance => armLength + handLength;

        /// <summary>
        /// Daca de pe sol nu ajunge la randul de sus (personaj scund sau cu brate scurte), cere scenei o treapta
        /// care ii aduce umarul la inaltimea mijlocului tablei. De acolo ajunge si sus, si jos.
        /// </summary>
        void RequestStepIfNeeded()
        {
            float top = board.CellBackPosition(0).y;
            float bottom = board.CellBackPosition(Board.CellCount - 1).y;
            float distance = MaxTouchDistance;
            float reachUp = Mathf.Sqrt(Mathf.Max(distance * distance - minStandDistance * minStandDistance, 0f));
            if (top - shoulderLocal.y > reachUp + StretchTolerance)
                room.BuildStep((top + bottom) / 2f - shoulderLocal.y);
        }

        Transform Bone(HumanBodyBones bone) => animator.isHuman ? animator.GetBoneTransform(bone) : null;

        // ------------------------------------------------------------------ IOpponentPresenter

        /// <summary>
        /// Personajul nivelului: 1 = modelul de baza, 2–4 = <see cref="levelModels"/>. Modelul se schimba pe loc
        /// (oasele si mesh-urile lui trec sub acest obiect, iar Animator-ul primeste avatarul lui); animatiile
        /// raman aceleasi, prin retargeting Humanoid. Apoi personajul e masurat si potrivit din nou la tabla.
        /// </summary>
        public void SetLevel(DifficultyLevel level)
        {
            if (animator == null) return;
            int look = Mathf.Clamp((int)level - 1, 0, levelModels.Length);
            if (look > 0 && levelModels[look - 1] == null)
            {
                Debug.Log($"[TRAVEE] Nivelul {(int)level} nu are personaj propriu (Personaj > Level Models); rămâne modelul de bază.");
                look = 0;
            }
            if (look == currentLook) return;

            if (!lookAvatars.ContainsKey(0)) lookAvatars[0] = animator.avatar;
            if (!storedLooks.ContainsKey(look) && !LoadLook(look)) return;

            Run(null);
            board.SetAITarget(-1);
            board.SetSeeThrough(false);
            atBoard = false;
            touching = leaving = false;
            handWeight = lookWeight = 0f;

            // Infatisarea curenta merge in garderoba, cea noua vine sub personaj (pastrand pozitiile locale).
            var stored = new GameObject($"Nivel{currentLook + 1}").transform;
            stored.SetParent(Wardrobe, false);
            MoveChildren(transform, stored);
            storedLooks[currentLook] = stored;

            var incoming = storedLooks[look];
            MoveChildren(incoming, transform);
            if (restPoses.TryGetValue(look, out var rest))
                foreach (var (bone, position, rotation, _) in rest)
                    if (bone != null) bone.SetLocalPositionAndRotation(position, rotation);
            storedLooks.Remove(look);
            Destroy(incoming.gameObject);

            animator.avatar = lookAvatars[look];
            animator.Rebind();
            currentLook = look;

            AdaptToBoard();
            Debug.Log($"[TRAVEE] Personajul nivelului {(int)level}: {(look == 0 ? "modelul de bază" : levelModels[look - 1].name)}.");
        }

        /// <summary>Copiaza modelul nivelului in garderoba si ii retine avatarul.</summary>
        bool LoadLook(int look)
        {
            var source = levelModels[look - 1];
            var sourceAnimator = source.GetComponentInChildren<Animator>(true);
            if (sourceAnimator == null || sourceAnimator.avatar == null || !sourceAnimator.avatar.isHuman)
            {
                Debug.LogWarning($"[TRAVEE] Modelul „{source.name}” nu are rig Humanoid (Animator cu avatar); " +
                                 "la nivelul acesta rămâne personajul de bază.");
                levelModels[look - 1] = null;
                return false;
            }

            var copy = Instantiate(source, Wardrobe, false);
            copy.name = $"Nivel{look + 1}";
            foreach (var extra in copy.GetComponents<Animator>()) Destroy(extra);   // Animator-ul e al personajului
            lookAvatars[look] = sourceAnimator.avatar;
            storedLooks[look] = copy.transform;
            restPoses[look] = CaptureRestPose(copy.transform);
            return true;
        }

        Transform Wardrobe
        {
            get
            {
                if (wardrobe != null) return wardrobe;
                wardrobe = new GameObject("Personaj (garderoba)").transform;
                wardrobe.SetParent(transform.parent, false);
                wardrobe.gameObject.SetActive(false);
                return wardrobe;
            }
        }

        static List<(Transform, Vector3, Quaternion, Vector3)> CaptureRestPose(Transform root)
        {
            var pose = new List<(Transform, Vector3, Quaternion, Vector3)>();
            foreach (var bone in root.GetComponentsInChildren<Transform>(true))
                if (bone != root) pose.Add((bone, bone.localPosition, bone.localRotation, bone.localScale));
            return pose;
        }

        static void MoveChildren(Transform from, Transform to)
        {
            var children = new List<Transform>();
            foreach (Transform child in from) children.Add(child);
            foreach (var child in children) child.SetParent(to, false);
        }

        /// <summary>Intrarea in scena: vine mergand din lateral pana la locul lui si face cu mana.</summary>
        public void Enter() => Run(EnterRoutine());

        public void OnMenu()
        {
            if (entering) return;               // nu intrerupem intrarea in scena
            atBoard = false;
            board.SetSeeThrough(false);
            Run(GoHome());
        }

        public void OnAffectedSideChanged(AffectedSide side)
        {
            var newHome = room.OpponentHome(SideFor(side));
            if (newHome == home) return;
            home = newHome;
            if (!entering) Run(GoHome());
        }

        public void OnMatchStart()
        {
            Run(GoHome(thenWave: true));
        }

        public void OnPatientTurn()
        {
            Run(PatientTurn());
        }

        public IEnumerator Think(float seconds)
        {
            Run(null);
            // Daca pacientul a mutat repede si personajul inca mergea spre locul lui, se opreste intai
            // si se intoarce spre tabla: altfel animatia „Thinking” s-ar amesteca cu mersul.
            Play(A.Idle);
            yield return TurnTo(FacePatientFrom(transform.position));
            lookTarget = board.transform.position;
            lookWeight = 0.7f;                  // se uita la tabla cat se gandeste
            Play(A.Think);
            yield return new WaitForSeconds(seconds);
        }

        public IEnumerator PlacePiece(int cell, Action place)
        {
            Run(null);
            atBoard = false;                    // (daca e deja la tabla, mersul de mai jos nu o face opaca)
            board.SetSeeThrough(true);

            // 1. Vine in spatele tablei, in dreptul casutei, la distanta de la care ajunge cu mana.
            var touch = board.CellBackPosition(cell);
            var stand = StandPointFor(touch, out var facing);
            yield return WalkTo(stand, facing);
            atBoard = true;

            // 2. Casuta aleasa se aprinde rosu (ca hover-ul pacientului) si personajul se uita la ea.
            //    Tot acum IK-ul preia mana dreapta, cat e inca langa corp (handWeight 0 → 1): de aici si pana la
            //    final, drumul mainii il decidem noi, nu animatia. Animatia singura ar duce mana prin tabla,
            //    pentru ca personajul sta mai aproape de tabla decat lungimea bratului.
            var shoulder = Bone(HumanBodyBones.RightUpperArm);
            var from = shoulder != null ? shoulder.position : transform.position + transform.rotation * shoulderLocal;
            // Tinta IK-ului e incheietura, nu degetele. O oprim intentionat PREA DEVREME: cu o mana intreaga
            // (degete intinse, plus o rezerva) inainte de tabla, pe linia umar → casuta. Ultimii centimetri ii
            // face corectia fina din LateUpdate, care apropie mana incet si se opreste la primul deget ajuns.
            plannedHandTarget = touch + (from - touch).normalized * (handLength * OpenHand);
            boardNormal = -board.transform.up;
            touchPoint = touch + boardNormal * TouchGap;            // osul degetului se opreste la 1,5 cm de tabla
            // Mana porneste exact de unde e acum (in Idle, langa sold) si se intoarce tot acolo: asa preluarea
            // de catre IK si eliberarea de la final nu mai muta mana deloc.
            var handNow = Bone(HumanBodyBones.RightHand);
            handRest = handNow != null ? handNow.position : from - Vector3.up * armLength;
            handCorrection = handFine = Vector3.zero;
            handPushBack = 0f;
            leaving = false;
            handReach = 0f;
            touching = true;

            board.SetAITarget(cell);
            Sfx.Play(Sound.Target, 0.7f);
            lookTarget = touch;
            lookWeight = 0.5f;                  // doar pe jumatate: cu capul aplecat de tot ar intra in tabla
            for (float t = 0; t < targetPreview; t += Time.deltaTime)
            {
                handWeight = Mathf.SmoothStep(0f, 1f, t / (targetPreview * 0.6f));
                yield return null;
            }
            handWeight = 1f;

            // 3. Animatia de „pune piesa” da miscarea corpului; mana aluneca de langa corp pana la casuta
            //    (handReach 0 → 1), piesa apare, apoi mana se retrage pe acelasi drum (handReach 1 → 0).
            string role = A.PlaceVariants[UnityEngine.Random.Range(0, A.PlaceVariants.Length)];
            float length = Length(role);
            float speed = length > 0f ? Mathf.Max(1f, length / MaxPlaceDuration) : 1f;
            float duration = length > 0f ? length / speed : 1.2f;       // fara animatie: doar mana, 1,2 s
            float hit = duration * A.PlaceHitTime(role);
            animator.speed = speed;
            Play(role);

            for (float t = 0; t < hit; t += Time.deltaTime)
            {
                handReach = Mathf.SmoothStep(0f, 1f, t / hit);
                yield return null;
            }
            handReach = 1f;
            // Apasarea: corectia fina (LateUpdate) duce degetul, incet, ultimii centimetri pana la casuta.
            // Piesa apare cand degetul a ajuns (sau dupa MaxPress secunde, ca jocul sa nu se blocheze).
            for (float t = 0; t < MaxPress && !Pressed(); t += Time.deltaTime) yield return null;
            place();                            // piesa apare; tabla stinge singura glow-ul rosu

            // Cat timp degetul mai sta pe casuta (TouchSettle), corpul trece din animatia de „pune piesa” in Idle.
            // Mana ramane tinuta de IK pe casuta. Abia cand Idle a preluat complet incepe eliberarea mainii:
            // altfel, in amestecul animatie + IK ar intra si poza animatiei de „pune piesa”, in care mana trece
            // prin tabla (personajul sta mai aproape decat lungimea bratului).
            animator.speed = 1f;
            Play(A.Idle, TouchSettle);
            yield return new WaitForSeconds(TouchSettle + 0.05f);
            // 4. Intoarcerea. Corpul e deja in Idle. Mana ramane condusa de IK si e dusa inapoi, pe acelasi drum
            //    cu arc, pana in punctul de unde a plecat (unde o tine si animatia Idle, langa sold), cu cotul
            //    tinut jos si in afara. Abia acolo IK-ul isi da drumul (handWeight 1 → 0) – fara nicio miscare,
            //    pentru ca mana e deja unde ar fi pus-o animatia.
            //    De ce nu „dam drumul” direct de pe casuta: Unity amesteca poza animatiei cu tinta IK-ului nu
            //    liniar, iar la ponderi mici bratul sarea brusc si cotul se rasucea. Iar o intoarcere mai rapida
            //    decat intinderea arata smucit, de aceea durata e cam cea a drumului spre casuta.
            float back = Mathf.Max(duration - hit - TouchSettle, hit * 0.9f);
            leaving = true;
            for (float t = 0; t < back; t += Time.deltaTime)
            {
                handReach = Mathf.SmoothStep(1f, 0f, t / back);
                yield return null;
            }
            handReach = 0f;
            for (float t = 0; t < ReleaseTime; t += Time.deltaTime)
            {
                handWeight = Mathf.SmoothStep(1f, 0f, t / ReleaseTime);
                yield return null;
            }
            touching = false;
            leaving = false;
            handWeight = 0f;
            // Intoarcerea la loc o face rutina urmatoare (randul pacientului sau finalul meciului).
        }

        /// <summary>A ajuns degetul la casuta? (cel mai apropiat os al mainii e la limita, cu 3 mm toleranta)</summary>
        bool Pressed()
        {
            float nearest = float.MaxValue;
            foreach (var bone in handBones)
                nearest = Mathf.Min(nearest, Vector3.Dot(bone.position - touchPoint, boardNormal));
            return nearest < 0.003f;
        }

        /// <summary>
        /// Unde sta personajul ca sa atinga punctul <paramref name="touch"/> de pe spatele tablei.
        /// Umarul drept vine in dreptul casutei, la o distanta la care bratul e intins <see cref="reach"/>
        /// din lungimea lui (Pitagora: stim distanta totala umar–casuta si diferenta de inaltime).
        /// </summary>
        Vector3 StandPointFor(Vector3 touch, out Quaternion facing)
        {
            var normal = -board.transform.up;   // dinspre tabla spre personaj
            normal.y = 0f;
            normal.Normalize();
            facing = Quaternion.LookRotation(-normal);

            float floor = room.StepHeight;                          // la tabla sta pe treapta (daca exista)
            float distance = TouchDistance;                         // umar → casuta
            float dy = touch.y - (floor + shoulderLocal.y);
            float horizontal = Mathf.Sqrt(Mathf.Max(distance * distance - dy * dy, 0f));
            horizontal = Mathf.Max(horizontal, minStandDistance);

            var shoulder = touch + normal * horizontal;             // unde trebuie sa ajunga umarul
            var stand = shoulder - facing * new Vector3(shoulderLocal.x, 0f, shoulderLocal.z);
            stand.y = floor;
            return stand;
        }

        public void OnMatchEnd(MatchOutcome outcome, bool celebrateDraw)
        {
            Run(MatchEnd(outcome, celebrateDraw));
        }

        // ------------------------------------------------------------------ rutine

        IEnumerator EnterRoutine()
        {
            entering = true;
            float outward = Mathf.Sign(home.x == 0 ? -1f : home.x);
            var start = home + new Vector3(outward * 1.8f, 0f, 0.4f);
            transform.SetPositionAndRotation(start, Quaternion.LookRotation(home - start));
            yield return WalkTo(home);
            entering = false;
            yield return Greet();
        }

        IEnumerator GoHome(bool thenWave = false)
        {
            yield return WalkTo(home);
            if (thenWave) yield return Greet();
        }

        IEnumerator PatientTurn()
        {
            yield return WalkTo(home);
            Play(A.Idle);

            float gaze = 0f, cooldown = 0f, waiting = 0f;
            bool lookedAround = false;
            while (true)
            {
                LookAtPatient(0.5f);
                cooldown -= Time.deltaTime;
                waiting += Time.deltaTime;
                gaze = IsPatientLookingAtMe() ? gaze + Time.deltaTime : 0f;

                if (gaze >= GazeHold && cooldown <= 0f)
                {
                    yield return Greet();           // pacientul s-a uitat la el → ii face cu mana
                    cooldown = WaveCooldown;
                    gaze = 0f;
                }
                else if (!lookedAround && waiting >= LookAroundAfter)
                {
                    lookedAround = true;
                    yield return OneShot(A.LookAround);
                }
                yield return null;
            }
        }

        IEnumerator MatchEnd(MatchOutcome outcome, bool celebrateDraw)
        {
            yield return WalkTo(home);
            LookAtPatient(0.6f);
            switch (outcome)
            {
                case MatchOutcome.PatientWin:
                case MatchOutcome.Draw when celebrateDraw:
                    Play(A.Clap);               // pacientul a castigat (sau remiza la nivelurile blande) → aplauze
                    Sfx.PlayLong(Sound.Applause, 0.9f);
                    break;
                case MatchOutcome.Draw:
                    yield return OneShot(A.Shrug);
                    break;
                default:
                    Play(A.Victory);            // discret si prietenos, nu triumfator
                    break;
            }
        }

        /// <summary>Face cu mana (fara sunet).</summary>
        IEnumerator Greet()
        {
            yield return Hold(A.Wave, waveDuration);
        }

        /// <summary>
        /// Merge pana la <paramref name="target"/>: se intoarce spre el, merge (cu sunet de pasi), apoi se
        /// intoarce spre pacient sau in directia <paramref name="facing"/>, daca e data.
        /// </summary>
        IEnumerator WalkTo(Vector3 target, Quaternion? facing = null)
        {
            target.y = room.FloorHeight(target);
            if ((transform.position - target).sqrMagnitude > 0.0004f)
            {
                lookWeight = 0f;
                Play(A.Walk);
                var direction = target - transform.position;
                direction.y = 0f;               // se intoarce doar pe orizontala, chiar daca urca pe treapta
                yield return TurnTo(Quaternion.LookRotation(direction));
                if (atBoard)                    // pleaca de la tabla: tabla redevine opaca
                {
                    atBoard = false;
                    board.SetSeeThrough(false);
                }

                float step = StepInterval * 0.5f;
                while (Flat(transform.position - target).sqrMagnitude > 0.0004f)
                {
                    // Merge pe orizontala; inaltimea o da „podeaua” (urca lin pe treapta din spatele tablei).
                    var next = Vector3.MoveTowards(Flat(transform.position), Flat(target), walkSpeed * Time.deltaTime);
                    next.y = room.FloorHeight(next);
                    transform.position = next;
                    step += Time.deltaTime;
                    if (step >= StepInterval)
                    {
                        step = 0f;
                        Sfx.PlayAt(Sound.Footstep, transform.position, 0.6f);
                    }
                    yield return null;
                }
                transform.position = target;
                Play(A.Idle);
            }
            yield return TurnTo(facing ?? FacePatientFrom(target));
        }

        IEnumerator TurnTo(Quaternion rotation)
        {
            var from = transform.rotation;
            if (Quaternion.Angle(from, rotation) < 1f) yield break;
            for (float t = 0; t < TurnTime; t += Time.deltaTime)
            {
                transform.rotation = Quaternion.Slerp(from, rotation, t / TurnTime);
                yield return null;
            }
            transform.rotation = rotation;
        }

        /// <summary>Animatie care ruleaza o singura data, apoi revine la Idle.</summary>
        IEnumerator OneShot(string role)
        {
            float length = Length(role);
            if (length <= 0f) yield break;
            Play(role);
            yield return new WaitForSeconds(Mathf.Max(0f, length - Fade));
            Play(A.Idle);
        }

        /// <summary>Tine o animatie care se repeta (ex. salutul) un anumit timp, apoi revine la Idle.</summary>
        IEnumerator Hold(string role, float seconds)
        {
            if (Length(role) <= 0f) yield break;
            Play(role);
            yield return new WaitForSeconds(seconds);
            Play(A.Idle);
        }

        /// <summary>Opreste rutina curenta a personajului si (optional) porneste alta.</summary>
        void Run(IEnumerator next)
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            if (entering)
            {
                // Intrarea a fost intrerupta (a inceput meciul): il punem direct la locul lui.
                entering = false;
                transform.SetPositionAndRotation(home, FacePatientFrom(home));
            }
            animator.speed = 1f;
            handWeight = 0f;
            touching = false;
            leaving = false;
            Sfx.StopLong();                     // aplauzele se opresc cand personajul trece la altceva
            board.SetAITarget(-1);              // daca a fost intrerupt inainte sa puna piesa
            if (next != null) routine = StartCoroutine(next);
        }

        // ------------------------------------------------------------------ privire si IK

        bool IsPatientLookingAtMe()
        {
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            var target = head != null ? head.position : transform.position + Vector3.up;
            return Vector3.Angle(patientHead.forward, target - patientHead.position) < gazeAngle;
        }

        void LookAtPatient(float weight)
        {
            lookTarget = patientHead.position;
            lookWeight = weight;
        }

        /// <summary>
        /// Corectia fina a atingerii. IK-ul duce INCHEIETURA la tinta, dar pe noi ne intereseaza DEGETUL, iar
        /// pozitia lui fata de incheietura depinde de animatie. LateUpdate ruleaza dupa animatie si IK, deci aici
        /// vedem unde a ajuns de fapt degetul: mutam tinta incheieturii cu o parte din eroarea ramasa. In cateva
        /// cadre, degetul ajunge pe casuta (bucla de reglaj, ca un regulator proportional).
        /// </summary>
        void LateUpdate()
        {
            if (!touching) return;

            // 0. Orientarea mainii. IK-ul duce incheietura unde trebuie, dar rotatia mainii ramane cea din
            //    animatie, care nu stie de tabla: degetele ajungeau sa arate in sus sau in lateral si mana atingea
            //    casuta cu dosul sau cu muchia. Aici rotim mana ca degetele sa arate spre casuta, treptat pe masura
            //    ce se apropie (handReach), dar fara sa indoim incheietura mai mult de MaxWristBend fata de antebrat.
            float aim = handWeight * Mathf.SmoothStep(0f, 1f, handReach);
            var hand = handBones.Count > 0 ? handBones[0] : null;
            if (aim > 0.001f && hand != null && fingertip != null && lowerArm != null)
            {
                var fingers = (fingertip.position - hand.position).normalized;      // unde arata degetele acum
                var forearm = (hand.position - lowerArm.position).normalized;
                var wanted = (touchPoint - hand.position).normalized;              // spre casuta
                wanted = Vector3.RotateTowards(forearm, wanted, MaxWristBend * Mathf.Deg2Rad, 0f);
                var turn = Quaternion.FromToRotation(fingers, wanted);
                hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, aim) * hand.rotation;
            }

            // 1. Niciun os al mainii nu are voie mai aproape de tabla decat TouchGap (pe drum: plus o rezerva).
            //    „nearest” = distanta celui mai apropiat os fata de limita permisa; negativ = a depasit-o.
            bool arrived = handReach >= 0.999f;
            // Rezerva de pe drum se aplica doar la dus: la intors, mana pleaca de la 1,5 cm de tabla si n-are de
            // ce sa fie impinsa brusc inapoi cu inca 3 cm.
            float clearance = arrived || leaving ? 0f : TravelMargin;
            float nearest = float.MaxValue;
            foreach (var bone in handBones)
                nearest = Mathf.Min(nearest, Vector3.Dot(bone.position - touchPoint, boardNormal) - clearance);
            if (nearest < 0f)
            {
                handPushBack -= nearest;                        // de la cadrul urmator: tinta retrasa cu cat a depasit
                handBones[0].position -= boardNormal * nearest; // in cadrul acesta: mutam direct mana (cu degetele ei) inapoi
            }
            else
            {
                // Cand e loc, retragerea se relaxeaza incet: cel mult 30 cm/s si cel mult jumatate din spatiul liber.
                handPushBack = Mathf.Max(0f, handPushBack - Mathf.Min(nearest * 0.5f, 0.3f * Time.deltaTime));
            }

            // 2. Cu mana ajunsa la casuta, aducem varful aratatorului pe punctul de atingere – incet (PressSpeed),
            //    ca o apasare, nu dintr-o smucitura.
            if (fingertip != null && arrived)
            {
                var error = touchPoint - fingertip.position;
                float towardBoard = Vector3.Dot(error, boardNormal);       // negativ = mai are de mers spre tabla
                // Inaintam spre tabla doar daca niciun alt deget nu e deja la limita; altfel corectam doar
                // lateral si pe inaltime.
                if ((handPushBack > 0f || nearest < 0.002f) && towardBoard < 0f) error -= boardNormal * towardBoard;
                var step = error * (1f - Mathf.Exp(-12f * Time.deltaTime));
                step = Vector3.ClampMagnitude(step, PressSpeed * Time.deltaTime);
                handFine = Vector3.ClampMagnitude(handFine + step, MaxCorrection);
            }
            handCorrection = handFine + boardNormal * handPushBack;
        }

        /// <summary>Apelat de Unity la fiecare frame (stratul Animator-ului are „IK Pass” activat).</summary>
        void OnAnimatorIK(int layerIndex)
        {
            // Doar capul si ochii (corp 0): rotirea trunchiului peste animatie producea pozitii ciudate.
            animator.SetLookAtWeight(lookWeight, 0f, 0.7f, 1f, 0.6f);
            animator.SetLookAtPosition(lookTarget);
            if (touching)
            {
                // Drumul mainii: de langa sold pana la casuta, cu un mic arc in lateral, departe de corp (o linie
                // dreapta trecea foarte aproape de burta si arata mecanic). Arcul nu e spre tabla: acolo mana ar
                // ajunge prea devreme langa ea.
                handTarget = Vector3.Lerp(handRest, plannedHandTarget + handCorrection, handReach)
                             + transform.right * (ArcOut * Mathf.Sin(handReach * Mathf.PI));

                // Cotul: fara indicatie, IK-ul il pune unde il lasa animatia, iar acolo cotul sarea brusc dintr-o
                // parte in alta (mai ales la intoarcere). Ii dam o directie fixa, ca la un brat real: in afara
                // (spre dreapta personajului), in jos si putin in spate. Din directia asta pastram doar partea
                // perpendiculara pe linia umar → mana: cand bratul atarna in jos, „in jos” ar fi chiar de-a lungul
                // bratului, iar o indicatie de-a lungul bratului e nedefinita si face cotul sa sara.
                if (upperArm != null)
                {
                    var middle = (upperArm.position + handTarget) * 0.5f;
                    var axis = (handTarget - upperArm.position).normalized;
                    var bend = transform.right * 0.7f - Vector3.up * 0.6f - transform.forward * 0.25f;
                    bend = Vector3.ProjectOnPlane(bend, axis);
                    if (bend.sqrMagnitude < 1e-4f) bend = transform.right;
                    var elbow = middle + bend.normalized * (armLength * 0.6f);
                    animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, handWeight);
                    animator.SetIKHintPosition(AvatarIKHint.RightElbow, elbow);
                }
            }
            else
            {
                animator.SetIKHintPositionWeight(AvatarIKHint.RightElbow, 0f);
            }
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, handWeight);
            animator.SetIKPosition(AvatarIKGoal.RightHand, handTarget);
        }

        // ------------------------------------------------------------------ utilitare

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        Quaternion FacePatientFrom(Vector3 position)
        {
            var toPatient = room.Camera.transform.position - position;
            toPatient.y = 0f;
            return Quaternion.LookRotation(toPatient);
        }

        AffectedSide SideFor(AffectedSide affected)
        {
            var healthy = affected == AffectedSide.Left ? AffectedSide.Right : AffectedSide.Left;
            switch (placement)
            {
                case OpponentPlacement.AffectedSide: return affected;
                case OpponentPlacement.HealthySide: return healthy;
                case OpponentPlacement.Left: return AffectedSide.Left;
                default: return AffectedSide.Right;
            }
        }

        void Play(string role, float fade = Fade)
        {
            int hash = Animator.StringToHash(role);
            if (animator.HasState(0, hash)) animator.CrossFadeInFixedTime(hash, fade, 0);
        }

        float Length(string role) =>
            A.Files.TryGetValue(role, out var file) && lengths.TryGetValue(file, out var length) ? length : 0f;
    }
}
