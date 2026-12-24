using UnityEngine;

// Keeps an object at another's position and rotation without taking on its scale. Goes when it goes.
public class FollowTransform : MonoBehaviour {

    public Transform target;

    void LateUpdate() {
        if (target == null) {
            Destroy(gameObject);
            return;
        }
        transform.SetPositionAndRotation(target.position, target.rotation);
    }
}
