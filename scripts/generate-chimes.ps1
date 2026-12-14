[CmdletBinding()]
param(
    [string]$OutputDir = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path (Split-Path -Parent $PSScriptRoot) 'src\WaktuSholat.App\Assets'
}

$source = @'
using System;
using System.IO;
using System.Text;

public static class HijazChimeSynthesizer
{
    private const int SampleRate = 22050;
    private const int TotalSamples = SampleRate * 2; // 2.000s mono PCM

    private struct NoteEvent
    {
        public double StartSec;
        public double FreqHz;
        public double Amplitude;
        public double DecayRate;
        public double AttackSec;
        public double BellMix;

        public NoteEvent(double startSec, double freqHz, double amplitude, double decayRate, double attackSec = 0.008, double bellMix = 0.14)
        {
            StartSec = startSec;
            FreqHz = freqHz;
            Amplitude = amplitude;
            DecayRate = decayRate;
            AttackSec = attackSec;
            BellMix = bellMix;
        }
    }

    public static void GenerateAll(string outputDir)
    {
        Directory.CreateDirectory(outputDir);

        // Maqam Hijaz on D: D4(293.66), Eb4(311.13), F#4(369.99), G4(392.00), A4(440.00), D5(587.33), D3(146.83)
        WriteChime(Path.Combine(outputDir, "chime-pre-prayer.wav"), new[]
        {
            new NoteEvent(0.02, 293.665, 0.44, 3.2, 0.009, 0.12), // D4
            new NoteEvent(0.32, 311.127, 0.48, 3.0, 0.009, 0.13), // Eb4
            new NoteEvent(0.64, 369.994, 0.56, 2.0, 0.009, 0.16), // F#4
            new NoteEvent(0.65, 587.330, 0.18, 2.4, 0.010, 0.24)  // D5 soft bell halo
        });

        WriteChime(Path.Combine(outputDir, "chime-exact-time.wav"), new[]
        {
            new NoteEvent(0.02, 440.000, 0.48, 3.1, 0.007, 0.14), // A4
            new NoteEvent(0.28, 369.994, 0.48, 3.0, 0.007, 0.14), // F#4
            new NoteEvent(0.54, 311.127, 0.46, 2.9, 0.007, 0.14), // Eb4
            new NoteEvent(0.82, 293.665, 0.62, 1.7, 0.008, 0.15), // D4 tonic resolution
            new NoteEvent(0.83, 146.832, 0.24, 1.8, 0.010, 0.04), // D3 warm body
            new NoteEvent(0.84, 440.000, 0.18, 2.1, 0.010, 0.18)  // A4 fifth shimmer
        });

        WriteChime(Path.Combine(outputDir, "chime-ending-soon.wav"), new[]
        {
            new NoteEvent(0.02, 392.000, 0.46, 4.5, 0.006, 0.15), // Pulse 1: G4
            new NoteEvent(0.20, 369.994, 0.48, 4.4, 0.006, 0.15), // F#4
            new NoteEvent(0.38, 311.127, 0.46, 3.6, 0.006, 0.15), // Eb4
            new NoteEvent(0.78, 369.994, 0.50, 4.2, 0.006, 0.15), // Pulse 2: F#4
            new NoteEvent(0.96, 311.127, 0.50, 4.0, 0.006, 0.15), // Eb4
            new NoteEvent(1.14, 293.665, 0.56, 2.3, 0.007, 0.16)  // D4
        });

        WriteChime(Path.Combine(outputDir, "chime-special-day.wav"), new[]
        {
            new NoteEvent(0.02, 293.665, 0.42, 3.4, 0.007, 0.14), // D4
            new NoteEvent(0.20, 311.127, 0.44, 3.4, 0.007, 0.14), // Eb4
            new NoteEvent(0.38, 369.994, 0.48, 3.2, 0.007, 0.15), // F#4
            new NoteEvent(0.56, 440.000, 0.52, 2.8, 0.007, 0.16), // A4
            new NoteEvent(0.78, 293.665, 0.46, 1.6, 0.009, 0.12), // Radiant chord: D4
            new NoteEvent(0.79, 369.994, 0.34, 1.8, 0.009, 0.15), // F#4
            new NoteEvent(0.80, 440.000, 0.32, 1.8, 0.009, 0.18), // A4
            new NoteEvent(0.81, 587.330, 0.36, 1.9, 0.009, 0.25)  // D5 octave shimmer
        });
    }

    private static void WriteChime(string path, NoteEvent[] notes)
    {
        double[] dry = new double[TotalSamples];

        for (int i = 0; i < TotalSamples; i++)
        {
            double t = (double)i / SampleRate;
            double sample = 0.0;

            for (int n = 0; n < notes.Length; n++)
            {
                NoteEvent note = notes[n];
                double dt = t - note.StartSec;
                if (dt < 0.0)
                {
                    continue;
                }

                double env = dt < note.AttackSec
                    ? 0.5 * (1.0 - Math.Cos(Math.PI * dt / note.AttackSec))
                    : 1.0;

                double body =
                    1.00 * Math.Sin(2.0 * Math.PI * note.FreqHz * dt) * Math.Exp(-note.DecayRate * dt) +
                    0.46 * Math.Sin(2.0 * Math.PI * note.FreqHz * 2.0 * dt) * Math.Exp(-(note.DecayRate * 1.45) * dt) +
                    0.22 * Math.Sin(2.0 * Math.PI * note.FreqHz * 3.0 * dt) * Math.Exp(-(note.DecayRate * 2.1) * dt) +
                    0.10 * Math.Sin(2.0 * Math.PI * note.FreqHz * 4.0 * dt) * Math.Exp(-(note.DecayRate * 2.9) * dt) +
                    0.05 * Math.Sin(2.0 * Math.PI * note.FreqHz * 5.0 * dt) * Math.Exp(-(note.DecayRate * 3.6) * dt);

                double bell = note.BellMix * Math.Sin(2.0 * Math.PI * note.FreqHz * 2.002 * dt) * Math.Exp(-(note.DecayRate * 1.25) * dt);

                sample += note.Amplitude * env * (body + bell);
            }

            dry[i] = sample;
        }

        // Two-tap early reflection delay for warm acoustic space without extending past 2.000s.
        int tap1 = (int)(0.055 * SampleRate);
        int tap2 = (int)(0.115 * SampleRate);
        double[] wet = new double[TotalSamples];
        int fadeOutSamples = (int)(0.160 * SampleRate);
        int fadeStart = TotalSamples - fadeOutSamples;

        double peak = 0.0;
        for (int i = 0; i < TotalSamples; i++)
        {
            double s = dry[i];
            if (i >= tap1) s += 0.18 * dry[i - tap1];
            if (i >= tap2) s += 0.10 * dry[i - tap2];

            if (i >= fadeStart)
            {
                double u = (double)(i - fadeStart) / fadeOutSamples;
                s *= 0.5 * (1.0 + Math.Cos(Math.PI * u));
            }

            s = Math.Tanh(s * 0.9);
            wet[i] = s;
            double abs = Math.Abs(s);
            if (abs > peak) peak = abs;
        }

        double gain = peak > 1e-9 ? 0.82 / peak : 1.0;

        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var bw = new BinaryWriter(fs, Encoding.ASCII))
        {
            int dataBytes = TotalSamples * 2;
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(Encoding.ASCII.GetBytes("WAVE"));
            bw.Write(Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1); // PCM
            bw.Write((short)1); // Mono
            bw.Write(SampleRate);
            bw.Write(SampleRate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);

            for (int i = 0; i < TotalSamples; i++)
            {
                int pcm = (int)Math.Round(wet[i] * gain * 32767.0);
                if (pcm > short.MaxValue) pcm = short.MaxValue;
                if (pcm < short.MinValue) pcm = short.MinValue;
                bw.Write((short)pcm);
            }
        }
    }
}
'@

Add-Type -TypeDefinition $source -Language CSharp
[HijazChimeSynthesizer]::GenerateAll($OutputDir)
Write-Host "Generated 4 Hijaz chimes in $OutputDir"
