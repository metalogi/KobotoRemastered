using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Keyboard and gamepad steering for desktop.
// A/D or the arrow keys give the same tilt as the touch controls (TouchSettings.Strength); holding
// Shift gives full tilt. Keys ease in (InputRamp). A gamepad left stick gives analogue tilt up to full.
public class InputModuleKeys : InputModule {

    readonly InputRamp ramp = new InputRamp();

    // Called once every physics step.
    public override float Read() {
        bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
        bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        float move = Steer(left, right, shift, Input.GetAxisRaw("Horizontal"));
        float eased = ramp.Next((right ? 1f : 0f) - (left ? 1f : 0f), Time.fixedDeltaTime);
        return left || right ? move * Mathf.Abs(eased) : move;
    }

    // The "Horizontal" axis is the stick, but the same keys also push it all the way, so it only counts
    // while none of them is held.
    public static float Steer(bool left, bool right, bool shift, float axis) {
        if (!left && !right) return Mathf.Clamp(axis, -1f, 1f);
        float strength = shift ? 1f : TouchSettings.Strength;
        return (right ? strength : 0f) - (left ? strength : 0f);
    }
}
