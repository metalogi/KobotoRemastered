using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EInputType {
    Keys,
    Swipe,
    Tilt
}

public class InputData {
    public float move;
    public float brake;
}

public class InputManager : MonoBehaviour {

    static InputManager instance;
    EInputType inputType;

    Dictionary<EInputType, InputModule> inputModules;
    HashSet<InputModule> activeModules;

    float inputValue;
    InputData data;

    public static InputManager Instance {
        get {
            return instance;
        }
    }

	void Awake() {
        if (instance != null) {
            Destroy(gameObject);
            return;
        }
        instance = this;

        data = new InputData();
        activeModules = new HashSet<InputModule>();
        inputModules = new Dictionary<EInputType, InputModule>();
        inputModules.Add(EInputType.Swipe, GetComponent<InputModuleSwipe>());
        inputModules.Add(EInputType.Keys, GetComponent<InputModuleKeys>());
        inputModules.Add(EInputType.Tilt, GetComponent<InputModuleTilt>());

        foreach (var module in inputModules.Values) {
            module.Enable(false);
        }

        // Tilt in phone apps (and in the editor, where Unity Remote can supply it); keyboard/gamepad
        // and the on-screen slider everywhere else. That includes web pages opened on a phone
        // (isMobilePlatform is true there too), where tilt is unreliable and iOS asks permission.
        bool phoneApp = Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer;
        if (Application.isEditor || !phoneApp) {
            EnableInputType(EInputType.Keys, true);
            EnableInputType(EInputType.Swipe, true);
        }
        if (Application.isEditor || phoneApp) {
            EnableInputType(EInputType.Tilt, true);
        }
	}
	
    public void EnableInputType(EInputType type, bool e) {
        InputModule module = inputModules[type];

        module.Enable(e);
        if (e) {
            activeModules.Add(module);
        } else {
            activeModules.Remove(module);
        }
    }

    public bool IsInputTypeEnabled(EInputType type) {
        return activeModules.Contains(inputModules[type]);
    }

    public InputData Read() {
        return data;
    }

    // Added to the player's input; tests use it to hold a direction.
    [System.NonSerialized]
    public float simulatedMove;

    public void FixedUpdate() {
        data.move = simulatedMove;

        foreach (InputModule module in activeModules) {
            data.move += module.Read();
        }

    }

}
