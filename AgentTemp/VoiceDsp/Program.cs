using System;
using System.IO;
using System.Text;

class Program
{
    const int OutRate = 44100;

    static void Main()
    {
        string baseDir = @"C:\Users\kaayr\OneDrive\Desktop\Karakule\KaraKule";
        string rawDir = Path.Combine(baseDir, @"AgentTemp\VoiceGen\raw");
        string outDir = Path.Combine(baseDir, @"Assets\Resources\Audio\Voice");
        string breathPath = Path.Combine(baseDir, @"Assets\Resources\Audio\SFX\sfx_low_o2_breath.wav");
        Directory.CreateDirectory(outDir);

        double[] breathSnippet = LoadBreathInhale(breathPath);

        ProcessTake(Path.Combine(rawDir, "raw_intro_kara.wav"),    Path.Combine(outDir, "vo_intro_kara.wav"),    Preset.KaraPA,     null);
        ProcessTake(Path.Combine(rawDir, "raw_intro_idris.wav"),   Path.Combine(outDir, "vo_intro_idris.wav"),   Preset.IdrisHelmet, breathSnippet);
        ProcessTake(Path.Combine(rawDir, "raw_ending_idris.wav"),  Path.Combine(outDir, "vo_ending_idris.wav"),  Preset.IdrisHelmet, null);
        ProcessTake(Path.Combine(rawDir, "raw_ending_kara.wav"),   Path.Combine(outDir, "vo_ending_kara.wav"),   Preset.KaraPA,     null);
        ProcessTake(Path.Combine(rawDir, "raw_ending_system.wav"), Path.Combine(outDir, "vo_ending_system.wav"), Preset.PodComputer, null);
    }

    enum Preset { KaraPA, IdrisHelmet, PodComputer }

    static double[] LoadBreathInhale(string path)
    {
        if (!File.Exists(path)) return Array.Empty<double>();
        var (mono, sr) = ReadWavMono(path);
        var rs = ResampleCubic(mono, sr, OutRate);

        // Extract first strong breath inhale window (~0.48s) near the start
        int start = Math.Min((int)(0.04 * OutRate), Math.Max(0, rs.Length - (int)(0.50 * OutRate)));
        int bestStart = start;
        double bestEnergy = 0;
        int win = (int)(0.48 * OutRate);
        for (int s = 0; s + win < Math.Min(rs.Length, (int)(1.8 * OutRate)); s += 440)
        {
            double e = 0;
            for (int k = 0; k < win; k++) e += rs[s + k] * rs[s + k];
            if (e > bestEnergy) { bestEnergy = e; bestStart = s; }
        }

        double[] slice = new double[win];
        Array.Copy(rs, bestStart, slice, 0, win);

        // Normalize gently to 0.16 peak with smooth 70ms fade-in & 90ms fade-out
        double peak = 1e-6;
        foreach (double v in slice) peak = Math.Max(peak, Math.Abs(v));
        double gain = 0.16 / peak;
        int fi = (int)(0.07 * OutRate);
        int fo = (int)(0.09 * OutRate);
        for (int i = 0; i < win; i++)
        {
            double env = 1.0;
            if (i < fi) env *= 0.5 * (1.0 - Math.Cos(Math.PI * i / fi));
            if (i > win - fo) env *= 0.5 * (1.0 - Math.Cos(Math.PI * (win - i) / fo));
            slice[i] *= gain * env;
        }
        return slice;
    }

    static void ProcessTake(string inPath, string outPath, Preset preset, double[] prependBreath)
    {
        var (rawMono, inRate) = ReadWavMono(inPath);
        double[] mono = ResampleCubic(rawMono, inRate, OutRate);
        mono = TrimSilence(mono, 0.005, (int)(0.04 * OutRate), (int)(0.10 * OutRate));

        if (prependBreath != null && prependBreath.Length > 0)
        {
            int gap = (int)(0.08 * OutRate);
            var combined = new double[prependBreath.Length + gap + mono.Length];
            Array.Copy(prependBreath, 0, combined, 0, prependBreath.Length);
            Array.Copy(mono, 0, combined, prependBreath.Length + gap, mono.Length);
            mono = combined;
        }

        int padPre = (int)(0.07 * OutRate);
        int padTail = (int)((preset == Preset.KaraPA ? 0.55 : preset == Preset.PodComputer ? 0.28 : 0.18) * OutRate);
        var padded = new double[padPre + mono.Length + padTail];
        Array.Copy(mono, 0, padded, padPre, mono.Length);
        mono = padded;

        double[] left = new double[mono.Length];
        double[] right = new double[mono.Length];

        if (preset == Preset.KaraPA)
        {
            var hp = Biquad.HighPass(OutRate, 275, 0.707);
            var lp = Biquad.LowPass(OutRate, 4700, 0.707);
            var eq = Biquad.Peaking(OutRate, 1950, 1.1, 2.8);

            var filtered = new double[mono.Length];
            for (int i = 0; i < mono.Length; i++)
                filtered[i] = eq.Process(lp.Process(hp.Process(mono[i])));

            // Subtle icy AI stereo micro-doubler + corridor reverb
            int dL = (int)(0.0065 * OutRate);
            int dR = (int)(0.0105 * OutRate);
            var revL = new SchroederReverb(OutRate, 0.70, 0);
            var revR = new SchroederReverb(OutRate, 0.70, 17);
            var wetLpL = Biquad.LowPass(OutRate, 3200, 0.707);
            var wetLpR = Biquad.LowPass(OutRate, 3200, 0.707);

            for (int i = 0; i < filtered.Length; i++)
            {
                double dry = filtered[i];
                double mL = i >= dL ? filtered[i - dL] * 0.10 : 0.0;
                double mR = i >= dR ? filtered[i - dR] * 0.10 : 0.0;
                double wL = wetLpL.Process(revL.Process(dry)) * 0.21;
                double wR = wetLpR.Process(revR.Process(dry)) * 0.21;
                left[i] = dry * 0.88 + mL + wL;
                right[i] = dry * 0.88 + mR + wR;
            }

            AddCommsClick(left, right, (int)(0.025 * OutRate), 0.11, 1750.0);
            AddCommsClick(left, right, Math.Max(0, filtered.Length - padTail + (int)(0.06 * OutRate)), 0.08, 1250.0);
        }
        else if (preset == Preset.IdrisHelmet)
        {
            var hp = Biquad.HighPass(OutRate, 95, 0.707);
            var warm = Biquad.Peaking(OutRate, 175, 0.9, 2.2);
            var cavity = Biquad.Peaking(OutRate, 780, 1.4, 1.6);
            var visorLp = Biquad.LowPass(OutRate, 5400, 0.707);

            var filtered = new double[mono.Length];
            for (int i = 0; i < mono.Length; i++)
                filtered[i] = visorLp.Process(cavity.Process(warm.Process(hp.Process(mono[i]))));

            int dL = (int)(0.0038 * OutRate);
            int dR = (int)(0.0069 * OutRate);
            for (int i = 0; i < filtered.Length; i++)
            {
                double dry = filtered[i];
                double eL = i >= dL ? filtered[i - dL] * 0.075 : 0.0;
                double eR = i >= dR ? filtered[i - dR] * 0.075 : 0.0;
                left[i] = dry * 0.95 + eL;
                right[i] = dry * 0.95 + eR;
            }

            AddCommsClick(left, right, (int)(0.020 * OutRate), 0.065, 2200.0);
        }
        else // PodComputer
        {
            var hp = Biquad.HighPass(OutRate, 180, 0.707);
            var pres = Biquad.Peaking(OutRate, 2200, 1.0, 2.0);
            var lp = Biquad.LowPass(OutRate, 6400, 0.707);
            var revL = new SchroederReverb(OutRate, 0.54, 0);
            var revR = new SchroederReverb(OutRate, 0.54, 13);

            for (int i = 0; i < mono.Length; i++)
            {
                double dry = lp.Process(pres.Process(hp.Process(mono[i])));
                left[i] = dry * 0.93 + revL.Process(dry) * 0.11;
                right[i] = dry * 0.93 + revR.Process(dry) * 0.11;
            }
        }

        // Normalize cleanly to -1.2 dBFS (0.87 peak) with gentle fade edges
        double peak = 1e-6;
        for (int i = 0; i < left.Length; i++)
        {
            peak = Math.Max(peak, Math.Abs(left[i]));
            peak = Math.Max(peak, Math.Abs(right[i]));
        }
        double normGain = 0.87 / peak;
        int edgeFade = (int)(0.015 * OutRate);
        for (int i = 0; i < left.Length; i++)
        {
            double fade = 1.0;
            if (i < edgeFade) fade = i / (double)edgeFade;
            else if (i > left.Length - edgeFade) fade = (left.Length - i) / (double)edgeFade;
            left[i] = Math.Tanh(left[i] * normGain * fade);
            right[i] = Math.Tanh(right[i] * normGain * fade);
        }

        WriteWavStereo(outPath, left, right, OutRate);
        Console.WriteLine($"{Path.GetFileName(outPath)}: {left.Length / (double)OutRate:0.00}s ({left.Length} samples)");
    }

    static void AddCommsClick(double[] L, double[] R, int startIdx, double amp, double freq)
    {
        int len = (int)(0.016 * OutRate);
        for (int i = 0; i < len && startIdx + i < L.Length; i++)
        {
            double t = i / (double)OutRate;
            double env = Math.Exp(-t * 260.0) * Math.Sin(Math.Min(1.0, i / 40.0) * Math.PI * 0.5);
            double sig = (Math.Sin(2.0 * Math.PI * freq * t) * 0.7 + Math.Sin(2.0 * Math.PI * freq * 1.47 * t) * 0.3) * amp * env;
            L[startIdx + i] += sig;
            R[startIdx + i] += sig;
        }
    }

    static double[] TrimSilence(double[] data, double threshold, int prePad, int postPad)
    {
        int first = 0;
        while (first < data.Length && Math.Abs(data[first]) < threshold) first++;
        int last = data.Length - 1;
        while (last > first && Math.Abs(data[last]) < threshold) last--;
        int s = Math.Max(0, first - prePad);
        int e = Math.Min(data.Length - 1, last + postPad);
        var res = new double[Math.Max(1, e - s + 1)];
        Array.Copy(data, s, res, 0, res.Length);
        return res;
    }

    static double[] ResampleCubic(double[] src, int srcRate, int dstRate)
    {
        if (srcRate == dstRate) return (double[])src.Clone();
        double ratio = srcRate / (double)dstRate;
        int outLen = Math.Max(1, (int)(src.Length / ratio));
        var dst = new double[outLen];
        for (int i = 0; i < outLen; i++)
        {
            double x = i * ratio;
            int idx = (int)x;
            double t = x - idx;
            double p0 = src[Math.Max(0, idx - 1)];
            double p1 = src[Math.Min(src.Length - 1, idx)];
            double p2 = src[Math.Min(src.Length - 1, idx + 1)];
            double p3 = src[Math.Min(src.Length - 1, idx + 2)];
            dst[i] = p1 + 0.5 * t * (p2 - p0 + t * (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3 + t * (3.0 * (p1 - p2) + p3 - p0)));
        }
        return dst;
    }

    static (double[] mono, int sampleRate) ReadWavMono(string path)
    {
        using var fs = File.OpenRead(path);
        using var br = new BinaryReader(fs);
        br.ReadBytes(12); // RIFF....WAVE
        int channels = 1, sr = 22050, bits = 16;
        byte[] data = Array.Empty<byte>();

        while (fs.Position + 8 <= fs.Length)
        {
            string id = Encoding.ASCII.GetString(br.ReadBytes(4));
            int size = br.ReadInt32();
            if (id == "fmt ")
            {
                br.ReadInt16(); // audio format
                channels = br.ReadInt16();
                sr = br.ReadInt32();
                br.ReadInt32();
                br.ReadInt16();
                bits = br.ReadInt16();
                if (size > 16) br.ReadBytes(size - 16);
            }
            else if (id == "data")
            {
                data = br.ReadBytes(size);
            }
            else
            {
                fs.Position += size;
            }
            if ((size & 1) == 1 && fs.Position < fs.Length) fs.Position++;
        }

        int bytesPerSample = Math.Max(1, bits / 8);
        int frames = data.Length / (channels * bytesPerSample);
        var mono = new double[frames];
        for (int f = 0; f < frames; f++)
        {
            double sum = 0;
            for (int c = 0; c < channels; c++)
            {
                int off = (f * channels + c) * bytesPerSample;
                short s = BitConverter.ToInt16(data, off);
                sum += s / 32768.0;
            }
            mono[f] = sum / channels;
        }
        return (mono, sr);
    }

    static void WriteWavStereo(string path, double[] L, double[] R, int sr)
    {
        int n = L.Length;
        using var fs = File.Create(path);
        using var bw = new BinaryWriter(fs);
        bw.Write(Encoding.ASCII.GetBytes("RIFF"));
        bw.Write(36 + n * 4);
        bw.Write(Encoding.ASCII.GetBytes("WAVE"));
        bw.Write(Encoding.ASCII.GetBytes("fmt "));
        bw.Write(16);
        bw.Write((short)1);
        bw.Write((short)2);
        bw.Write(sr);
        bw.Write(sr * 4);
        bw.Write((short)4);
        bw.Write((short)16);
        bw.Write(Encoding.ASCII.GetBytes("data"));
        bw.Write(n * 4);
        for (int i = 0; i < n; i++)
        {
            short sL = (short)Math.Clamp(Math.Round(L[i] * 32767.0), -32767, 32767);
            short sR = (short)Math.Clamp(Math.Round(R[i] * 32767.0), -32767, 32767);
            bw.Write(sL);
            bw.Write(sR);
        }
    }

    class Biquad
    {
        double a0, a1, a2, b1, b2, x1, x2, y1, y2;

        public static Biquad HighPass(double sr, double freq, double q)
        {
            double w0 = 2 * Math.PI * freq / sr;
            double alpha = Math.Sin(w0) / (2 * q);
            double c = Math.Cos(w0);
            double norm = 1 + alpha;
            return new Biquad { a0 = (1 + c) / 2 / norm, a1 = -(1 + c) / norm, a2 = (1 + c) / 2 / norm, b1 = -2 * c / norm, b2 = (1 - alpha) / norm };
        }

        public static Biquad LowPass(double sr, double freq, double q)
        {
            double w0 = 2 * Math.PI * freq / sr;
            double alpha = Math.Sin(w0) / (2 * q);
            double c = Math.Cos(w0);
            double norm = 1 + alpha;
            return new Biquad { a0 = (1 - c) / 2 / norm, a1 = (1 - c) / norm, a2 = (1 - c) / 2 / norm, b1 = -2 * c / norm, b2 = (1 - alpha) / norm };
        }

        public static Biquad Peaking(double sr, double freq, double q, double gainDb)
        {
            double A = Math.Pow(10, gainDb / 40.0);
            double w0 = 2 * Math.PI * freq / sr;
            double alpha = Math.Sin(w0) / (2 * q);
            double c = Math.Cos(w0);
            double norm = 1 + alpha / A;
            return new Biquad { a0 = (1 + alpha * A) / norm, a1 = -2 * c / norm, a2 = (1 - alpha * A) / norm, b1 = -2 * c / norm, b2 = (1 - alpha / A) / norm };
        }

        public double Process(double x)
        {
            double y = a0 * x + a1 * x1 + a2 * x2 - b1 * y1 - b2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y;
            return y;
        }
    }

    class SchroederReverb
    {
        readonly Comb[] combs;
        readonly AllPass[] allPasses;

        public SchroederReverb(int sr, double feedback, int stereoOffsetSamples)
        {
            int[] cLens = { (int)(0.0297 * sr) + stereoOffsetSamples, (int)(0.0371 * sr) + stereoOffsetSamples, (int)(0.0411 * sr) + stereoOffsetSamples, (int)(0.0437 * sr) + stereoOffsetSamples };
            combs = new Comb[cLens.Length];
            for (int i = 0; i < cLens.Length; i++) combs[i] = new Comb(cLens[i], feedback);
            allPasses = new[] { new AllPass((int)(0.005 * sr) + stereoOffsetSamples / 2), new AllPass((int)(0.0017 * sr)) };
        }

        public double Process(double x)
        {
            double s = 0;
            foreach (var c in combs) s += c.Process(x);
            s *= 0.25;
            foreach (var ap in allPasses) s = ap.Process(s);
            return s;
        }

        class Comb
        {
            readonly double[] buf; readonly double fb; int idx; double lp;
            public Comb(int len, double feedback) { buf = new double[Math.Max(16, len)]; fb = feedback; }
            public double Process(double x)
            {
                double outS = buf[idx];
                lp = lp * 0.25 + outS * 0.75;
                buf[idx] = x + lp * fb;
                idx = (idx + 1) % buf.Length;
                return outS;
            }
        }

        class AllPass
        {
            readonly double[] buf; int idx;
            public AllPass(int len) { buf = new double[Math.Max(8, len)]; }
            public double Process(double x)
            {
                double b = buf[idx];
                double outS = -x + b;
                buf[idx] = x + b * 0.5;
                idx = (idx + 1) % buf.Length;
                return outS;
            }
        }
    }
}
