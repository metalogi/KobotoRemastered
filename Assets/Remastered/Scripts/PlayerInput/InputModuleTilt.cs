using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InputModuleTilt : InputModule {

    // In a web page, turning the sensor on crashes the game in Unity's permission request.
    static bool Supported {
        get { return Application.platform != RuntimePlatform.WebGLPlayer; }
    }

    public override void Enable (bool e)
    {
        base.Enable (e);
        if (Supported) Input.gyro.enabled = e;
    }

    public override float Read() {
        return Supported ? Input.gyro.gravity.x : 0f;
    }
}
