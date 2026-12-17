using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Keyboard and gamepad steering for desktop.
// A/D or the arrow keys give half tilt; holding Shift gives full tilt.
// A gamepad left stick (the legacy "Horizontal" joystick axis) gives analogue tilt up to full.
public class InputModuleKeys : InputModule {

    const float keyTilt = 0.5f;

    public override float Read() {
        float v = 0f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) {
            v += keyTilt;
        }
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) {
            v -= keyTilt;
        }

        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) {
            v *= 2f;
        }

        // The "Horizontal" axis also includes the keys above, so only use it when it
        // is stronger than the keyboard value (i.e. a stick is being pushed).
        float axis = Input.GetAxisRaw("Horizontal");
        if (Mathf.Abs(axis) > Mathf.Abs(v)) {
            v = Mathf.Clamp(axis, -1f, 1f);
        }
        return v;
    }
}
