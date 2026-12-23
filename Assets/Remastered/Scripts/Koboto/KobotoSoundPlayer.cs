using UnityEngine;

// The creature's own sounds: its wheels, its voice (whoops, screams, cheers) and its knocks, as in the
// original's KobotoSounds.js and Juncore.js. Speeds are the original's at a tenth of the size.
public class KobotoSoundPlayer : MonoBehaviour {

    public AudioSource rollSound;

    // How loud rolling is at full speed. The tools' sounds are set to about the same loudness.
    const float rollLoudness = 0.5f;

    // It whoops flying up this fast, if this fast altogether, and screams falling this fast.
    const float whoopRise = 8f;
    const float whoopSpeed = 18f;
    const float screamFall = 19f;

    // Knocks from this fast, straight on to the surface, at full volume from the other.
    const float quietestKnock = 3f;
    const float loudestKnock = 23f;
    const float knockGap = 0.12f;

    AudioSource voice;
    float nextKnock;

    public void PlayRoll(float volume) {
        if (Sfx.WorldPaused) return;
        volume = Mathf.Clamp01 (volume) * rollLoudness;
        if (!rollSound.isPlaying) {
            rollSound.Play ();
            rollSound.volume = volume;
        } else {
            rollSound.volume = Mathf.Lerp (rollSound.volume, volume, 4f * Time.deltaTime);
        }
    }

    public void StopRoll() {
        rollSound.Stop ();
    }

    // Every physics step while it moves by itself. Creatures on springs do not whoop.
    public void UpdateAir(bool airborne, Vector3 velocity, bool onSpring) {
        if (!airborne) return;
        if (velocity.y < -screamFall) {
            Speak(ESound.Fall);
        } else if (velocity.y > whoopRise && velocity.magnitude > whoopSpeed && !onSpring) {
            Speak(ESound.Whoop);
        }
    }

    public void Rescued() {
        StopRoll();
        StopVoice();
        Sfx.Play(ESound.Celebrate);
    }

    public void Died(KobotoDeath death) {
        StopRoll();
        if (death == KobotoDeath.Lost) {
            Speak(ESound.Fall); // fell or flew out of the level
            return;
        }
        StopVoice();
        Sfx.Play(death == KobotoDeath.Drowned ? ESound.Splash : ESound.Splat);
    }

    // One thing at a time, and it finishes unless it lands.
    void Speak(ESound sound) {
        if (voice == null) voice = Sfx.AddSource(gameObject, sound);
        if (voice.isPlaying) return;
        if (Sfx.Choose(voice, sound, 1f)) voice.Play();
    }

    void StopVoice() {
        if (voice != null) voice.Stop();
    }

    void OnCollisionEnter(Collision collision) {
        if (collision.contactCount == 0) return;
        if (collision.collider.GetComponentInParent<Koboto>() == null) StopVoice();
        float speed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, collision.GetContact(0).normal));
        if (speed < quietestKnock || Time.time < nextKnock) return;
        nextKnock = Time.time + knockGap;
        Sfx.Play(ESound.Impact, Mathf.InverseLerp(quietestKnock, loudestKnock, speed));
    }
}
