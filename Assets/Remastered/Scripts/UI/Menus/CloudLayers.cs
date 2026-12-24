using System.Collections.Generic;
using UnityEngine;

// Makes overlapping clouds draw farthest first, each at its own depth. Left to Unity, background
// clouds draw in any order on phones (their graphics chips do not need solid things sorted, and the
// background counts as solid), and clouds placed at the same depth flicker through each other.
// The clouds of the title, world select and World 1 map screens are among the transparent things,
// which Unity sorts everywhere.
public static class CloudLayers {

    // Between the far scenery (w3_2) and the trees (w3_3).
    const int FirstQueue = 1003;
    const int QueuePlaces = 20;

    // view: the way the camera looks. gap: the least distance between two clouds along it.
    public static void Layer(List<Transform> clouds, Vector3 view, float gap) {
        clouds.Sort((a, b) => Vector3.Dot(b.position, view).CompareTo(Vector3.Dot(a.position, view)));
        for (int i = 1; i < clouds.Count; i++) {
            float tooFar = Vector3.Dot(clouds[i].position - clouds[i - 1].position, view) + gap;
            if (tooFar > 0f) clouds[i].position -= tooFar * view;
        }

        // In that order, as the parts of one cloud stay together, themselves farthest first.
        int place = 0;
        foreach (Transform cloud in clouds) {
            var cards = new List<Renderer>(cloud.GetComponentsInChildren<Renderer>(true));
            cards.Sort((a, b) => Vector3.Dot(b.transform.position, view).CompareTo(Vector3.Dot(a.transform.position, view)));
            foreach (Renderer card in cards) {
                if (card.sharedMaterial == null || card.sharedMaterial.shader.name != "CloudCard") continue;
                card.material.renderQueue = FirstQueue + Mathf.Min(place, QueuePlaces - 1);
                place++;
            }
        }
    }
}
