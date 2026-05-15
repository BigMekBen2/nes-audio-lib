using NesAudioLib.Models;

namespace NesAudioLib.Synthesis;

public class Envelope
{
    public float CalculateAmplitude(int framesSinceNoteOn, int framesSinceNoteOff, Instrument inst)
    {
        if (framesSinceNoteOn < inst.AttackFrames)
            return framesSinceNoteOn / (float)inst.AttackFrames;
        int postAttack = framesSinceNoteOn - inst.AttackFrames;
        if (postAttack < inst.DecayFrames)
        {
            float t = postAttack / (float)inst.DecayFrames;
            return 1f - t * (1f - inst.SustainLevel / 15f);
        }
        if (framesSinceNoteOff >= 0)
        {
            if (inst.ReleaseFrames <= 0) return 0f;
            float sustain = inst.SustainLevel / 15f;
            float t = Math.Min(framesSinceNoteOff / (float)inst.ReleaseFrames, 1f);
            return sustain * (1f - t);
        }
        return inst.SustainLevel / 15f;
    }
}
