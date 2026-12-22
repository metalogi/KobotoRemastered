using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EInputType {
    Keys,
    Swipe,
    Tilt,
    Hold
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
        inputModules.Add(EInputType.Hold, gameObject.AddComponent<InputModuleHold>());

        foreach (var module in inputModules.Values) {
            module.Enable(false);
        }

        // Keyboard/gamepad everywhere, plus the chosen way of steering by touch.
        EnableInputType(EInputType.Keys, true);
        ApplyTouchStyle();
        TouchSettings.Changed += ApplyTouchStyle;
	}

    void OnDestroy() {
        TouchSettings.Changed -= ApplyTouchStyle;
    }

    void ApplyTouchStyle() {
        EnableInputType(EInputType.Hold, TouchSettings.Style == ETouchStyle.Hold || TouchSettings.Style == ETouchStyle.Magnets);
        EnableInputType(EInputType.Swipe, TouchSettings.Style == ETouchStyle.Slider);
        EnableInputType(EInputType.Tilt, TouchSettings.Style == ETouchStyle.Tilt);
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
