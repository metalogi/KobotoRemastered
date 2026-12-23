using UnityEngine;

// Eases an on/off control in over TouchSettings.RampTime. Letting go stops at once, and changing
// direction starts again from nothing.
public class InputRamp {

    float direction;
    float amount;

    // direction is -1, 0 or 1; returns how much of it to apply, with the same sign.
    public float Next(float newDirection, float deltaTime) {
        if (newDirection != direction) {
            direction = newDirection;
            amount = 0f;
        }
        float time = TouchSettings.RampTime;
        amount = time > 0f ? Mathf.Min(1f, amount + deltaTime / time) : 1f;
        return direction * amount;
    }
}
