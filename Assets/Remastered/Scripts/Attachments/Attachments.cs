using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum EAttachmentType {
    Wheels,
    DoubleWheels,
    Spring,
    Magnet,
    Propellor,
    Parachute,
    Hammer,
    Jetpack,
    Catapult
}

public enum EAttachmentTarget {
    Wheels,
    Bottom,
    Top,
    Front,
    Jetpack,
    Back
}

public enum EColliderType {
    Box,
    Capsule
}

public static class Attachments  {

    static Dictionary<EAttachmentType, GameObject> templates;


    public static AttachmentBase CreateNewAttachment(EAttachmentType type) {
        if (templates == null) {
            templates = new Dictionary<EAttachmentType, GameObject>();
        }

        GameObject template = null;
        if (!templates.TryGetValue(type, out template)) {
            template = Resources.Load<GameObject>("Prefabs/Attachments/" + type.ToString());
            templates[type] = template;
        }

        if (template == null) {
            Debug.LogError("No attachment prefab at Resources/Prefabs/Attachments/" + type);
            return null;
        }
        var attachmentObj = GameObject.Instantiate(template);
        return attachmentObj.GetComponent<AttachmentBase>();

    }

    public static EAttachmentTarget AttachmentTarget(EAttachmentType type) {
        switch (type) {
        case EAttachmentType.Wheels:
        case EAttachmentType.DoubleWheels:
                return EAttachmentTarget.Wheels;

        case EAttachmentType.Spring:
            return EAttachmentTarget.Bottom;

        case EAttachmentType.Hammer:
            return EAttachmentTarget.Front;
        case EAttachmentType.Jetpack:
            return EAttachmentTarget.Jetpack;
        case EAttachmentType.Catapult:
            // The original mounted the catapult on the side opposite the hammer.
            return EAttachmentTarget.Back;

            
        }
        
        return EAttachmentTarget.Top;
    }

}
