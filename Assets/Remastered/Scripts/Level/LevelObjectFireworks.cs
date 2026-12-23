using System.Collections.Generic;
using UnityEngine;

// Fireworks at a house once the level is won, with a bang as each rocket bursts (it bursts as it
// dies: the bursts are its sub-emitter).
public class LevelObjectFireworks : LevelObjectBase{

    public GameObject fireworkVFXObj;

    // Seconds between bangs at the least, over all the level's fireworks.
    const float bangGap = 0.08f;
    static float nextBang;

    ParticleSystem rockets;
    ParticleSystem.Particle[] particles;
    Dictionary<uint, Vector3> flying = new Dictionary<uint, Vector3>();
    Dictionary<uint, Vector3> flyingNow = new Dictionary<uint, Vector3>();

    protected override void DidEnterGameState(EGameState gameState, EGameState fromState) {
        base.DidEnterGameState(gameState, fromState);
        bool on = (gameState == EGameState.Won);
        fireworkVFXObj.SetActive (on);
        rockets = fireworkVFXObj.GetComponent<ParticleSystem> ();
        rockets.Play ();
        flying.Clear();
        nextBang = 0f;
    }

    void LateUpdate() {
        if (currentGameState != EGameState.Won || rockets == null) return;
        if (particles == null) particles = new ParticleSystem.Particle[Mathf.Min(rockets.main.maxParticles, 256)];
        int count = rockets.GetParticles(particles);
        flyingNow.Clear();
        for (int i = 0; i < count; i++) flyingNow[particles[i].randomSeed] = particles[i].position;
        foreach (var rocket in flying) {
            if (!flyingNow.ContainsKey(rocket.Key)) Bang(rocket.Value);
        }
        var before = flying;
        flying = flyingNow;
        flyingNow = before;
    }

    // They are far behind the level, so rather than falling off to nothing they only sound from the
    // side they are on.
    void Bang(Vector3 position) {
        if (Time.time < nextBang) return;
        nextBang = Time.time + bangGap;
        if (rockets.main.simulationSpace == ParticleSystemSimulationSpace.Local) position = rockets.transform.TransformPoint(position);
        Camera cam = Camera.main;
        float pan = cam != null ? Mathf.Clamp(cam.WorldToViewportPoint(position).x * 2f - 1f, -1f, 1f) * 0.6f : 0f;
        Sfx.Play(ESound.Firework, Random.Range(0.6f, 1f), pan);
    }
}
