using Newtonsoft.Json;
using Travee.Activity;
using UnityEngine;

namespace Travee.TicTacToe.VR
{
    /// <summary>
    /// Componenta ceruta de platforma TRAVEE (vezi ghidul, Listarea 1): primeste de la aplicatia TraveeMDM
    /// parametrii si comenzile terapeutului si trimite inapoi rezultatul. Trebuie sa stea pe un obiect din
    /// scena de pornire, care nu se sterge. Structura urmeaza exemplul „Example Game” din pachetul TRAVEE.
    /// </summary>
    public class SessionContainer : SessionContainerBase
    {
        [SerializeField, Tooltip("Parametrii primiti (doar pentru vizualizare in Inspector).")]
        protected InputData _inputData;

        [SerializeField] protected ClinicalUseController _clinicalUseController;
        [SerializeField] protected HomeUseController _homeUseController;

        protected GameManagerBase _mainController;

        /// <summary>True dupa ce platforma (sau modul de proba) a trimis parametrii exercitiului.</summary>
        public bool IsInitialized => _mainController != null;

        /// <summary>Context clinic: TraveeMDM porneste exercitiul si trimite parametrii (JSON).</summary>
        public override void OnInit(string json)
        {
            Debug.Log("[TRAVEE] OnInit: " + json);
            _inputData = JsonUtility.FromJson<InputData>(json);
            _clinicalUseController.Init(_inputData);
            _mainController = _clinicalUseController;
        }

        /// <summary>Acasa: parametrii vin din prescriptie.</summary>
        public override void OnInitHomeUse(string json)
        {
            Debug.Log("[TRAVEE] OnInitHomeUse: " + json);
            _inputData = JsonUtility.FromJson<InputData>(json);
            _homeUseController.Init(_inputData);
            _mainController = _homeUseController;
        }

        /// <summary>Terapeutul a schimbat un parametru marcat „runtimeUpdate” in timpul exercitiului.</summary>
        public override void OnUpdate(string json)
        {
            Debug.Log("[TRAVEE] OnUpdate: " + json);
            _inputData = JsonUtility.FromJson<InputData>(json);
            _clinicalUseController.UpdateGame(_inputData);
        }

        /// <summary>Butoanele din platforma web: „Start Game” si „Stop Game” (vezi XSi0Parameters.json).</summary>
        public override void OnCustomEvent(string eventName)
        {
            Debug.Log("[TRAVEE] OnCustomEvent: " + eventName);
            if (eventName == "startgame") _clinicalUseController.StartGame();
            if (eventName == "stopgame") _clinicalUseController.StopGame();
        }

        /// <summary>Terapeutul a apasat „Stop Activity”: trimitem rezultatul.</summary>
        public override void OnStop()
        {
            if (_mainController == _clinicalUseController) _clinicalUseController.StopGame();
            string output = JsonConvert.SerializeObject(_mainController != null ? _mainController.OutputData : new OutputData());
            OnStop(output);
        }

        public override void OnStopHomeUse() => _homeUseController.StopGame();

        public override void OnHomeUseContinue() => _homeUseController.StartIteration();

        public override void OnHomeUseExit() => _homeUseController.ExitGame();
    }
}
