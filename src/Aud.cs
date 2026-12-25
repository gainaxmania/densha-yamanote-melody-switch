using System; using System.IO; using System.Text; using System.Collections.Generic;
// Audio helpers for the melody patch: load, trim, loudness (ITU-R BS.1770), limiter, WAV writer.
public static class Aud {
  public static int Fs;
  public static double[] Load(string f) { // mono downmix
    var b = File.ReadAllBytes(f); int p = 12, ch = 0, bits = 0; double[] m = null;
    while (p + 8 <= b.Length) { string id = Encoding.ASCII.GetString(b, p, 4); int n = BitConverter.ToInt32(b, p + 4); if (n < 0 || n > b.Length - p - 8) n = b.Length - p - 8;
      if (id == "fmt ") { ch = BitConverter.ToInt16(b, p + 10); Fs = BitConverter.ToInt32(b, p + 12); bits = BitConverter.ToInt16(b, p + 22); }
      if (id == "data") { if (bits != 16) throw new Exception("need 16-bit: " + f); int s = n / 2 / ch; m = new double[s]; for (int i = 0; i < s; i++) { double v = 0; for (int k = 0; k < ch; k++) v += BitConverter.ToInt16(b, p + 8 + 2 * (i * ch + k)); m[i] = v / ch / 32768.0; } }
      p += 8 + n + (n & 1); }
    return m; }
  public static double[] To44100(double[] x) { // exact 2x windowed-sinc upsample from 22050
    if (Fs == 44100) return x; if (Fs != 22050) throw new Exception("rate " + Fs);
    const int R = 32; var y = new double[x.Length * 2]; var h = new double[2 * R]; double sum = 0;
    for (int k = 0; k < 2 * R; k++) { double t = k - R + 0.5; double w = 0.42 + 0.5 * Math.Cos(Math.PI * t / R) + 0.08 * Math.Cos(2 * Math.PI * t / R); h[k] = Math.Sin(Math.PI * t) / (Math.PI * t) * w; sum += h[k]; }
    for (int i = 0; i < x.Length; i++) { y[2 * i] = x[i]; double s = 0; for (int k = 0; k < 2 * R; k++) { int j = i + 1 + k - R; if (j >= 0 && j < x.Length) s += x[j] * h[k]; } y[2 * i + 1] = s / sum; }
    Fs = 44100; return y; }
  public static double[] Cut(double[] x, double a, double b, double fade) { int i0 = Math.Max(0, (int)(a * Fs)), i1 = Math.Min(x.Length, (int)(b * Fs)), n = i1 - i0; var y = new double[n]; Array.Copy(x, i0, y, 0, n); int fi = (int)(0.003 * Fs), fo = (int)(fade * Fs); for (int i = 0; i < fi && i < n; i++) y[i] *= (double)i / fi; for (int i = 0; i < fo && i < n; i++) y[n - 1 - i] *= 0.5 - 0.5 * Math.Cos(Math.PI * i / fo); return y; }
  static double[] Bq(double[] x, double b0, double b1, double b2, double a1, double a2) { var y = new double[x.Length]; double x1 = 0, x2 = 0, y1 = 0, y2 = 0; for (int i = 0; i < x.Length; i++) { double v = b0 * x[i] + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2; x2 = x1; x1 = x[i]; y2 = y1; y1 = v; y[i] = v; } return y; }
  public static double[] HighPass(double[] x, double f) { foreach (double q in new double[] { 0.5412, 1.3066 }) { double k = Math.Tan(Math.PI * f / Fs), d = 1 + k / q + k * k; x = Bq(x, 1 / d, -2 / d, 1 / d, 2 * (k * k - 1) / d, (1 - k / q + k * k) / d); } return x; } // 4th-order Butterworth
  public static double Lufs(double[] x) { double fs = Fs, K = Math.Tan(Math.PI * 1681.974450955533 / fs), Q = 0.7071752369554196, Vh = Math.Pow(10, 3.999843853973347 / 20), Vb = Math.Pow(Vh, 0.4996667741545416), a0 = 1 + K / Q + K * K; double K1 = Math.Tan(Math.PI * 38.13547087602444 / fs), Q1 = 0.5003270373238773, d0 = 1 + K1 / Q1 + K1 * K1;
    var c = Bq(x, (Vh + Vb * K / Q + K * K) / a0, 2 * (K * K - Vh) / a0, (Vh - Vb * K / Q + K * K) / a0, 2 * (K * K - 1) / a0, (1 - K / Q + K * K) / a0); c = Bq(c, 1, -2, 1, 2 * (K1 * K1 - 1) / d0, (1 - K1 / Q1 + K1 * K1) / d0);
    int w = (int)(0.4 * fs), h = (int)(0.1 * fs); var z = new List<double>(); for (int i = 0; i + w <= c.Length; i += h) { double s = 0; for (int j = 0; j < w; j++) s += c[i + j] * c[i + j]; z.Add(s / w); }
    double g = Lk(Gate(z, -70)); return Lk(Gate(z, g - 10)); }
  static double Lk(double v) { return -0.691 + 10 * Math.Log10(v + 1e-15); }
  static double Gate(List<double> z, double th) { double s = 0; int n = 0; foreach (var v in z) if (Lk(v) > th) { s += v; n++; } return n == 0 ? 1e-15 : s / n; }
  public static double PeakDb(double[] x) { double p = 0; foreach (var v in x) p = Math.Max(p, Math.Abs(v)); return 20 * Math.Log10(p + 1e-12); }
  public static double MaxReduction;
  // gain to target then look-ahead peak limiter; iterates so the final loudness hits the target
  public static double[] Normalize(double[] x, double target, double ceilDb) { double g = target - Lufs(x); double[] y = x; for (int it = 0; it < 6; it++) { y = Limit(x, Math.Pow(10, g / 20), Math.Pow(10, ceilDb / 20)); double e = target - Lufs(y); if (Math.Abs(e) < 0.05) break; g += e; } return y; }
  static double[] Limit(double[] x, double g, double c) { int n = x.Length, L = (int)(0.004 * Fs); var need = new double[n]; for (int i = 0; i < n; i++) { double a = Math.Abs(x[i] * g); need[i] = a > c ? c / a : 1; }
    var mn = new double[n]; var dq = new LinkedList<int>(); for (int i = 0; i < n + L; i++) { if (i < n) { while (dq.Count > 0 && need[dq.Last.Value] >= need[i]) dq.RemoveLast(); dq.AddLast(i); } int t = i - L; if (t >= 0) { while (dq.First.Value < t - L) dq.RemoveFirst(); mn[t] = dq.First.Value <= t + L ? need[dq.First.Value] : 1; } }
    double rel = Math.Exp(-1 / (0.06 * Fs)), e = 1; var env = new double[n]; for (int i = 0; i < n; i++) { e = mn[i] < e ? mn[i] : 1 - (1 - e) * rel; if (e > mn[i]) e = mn[i]; env[i] = e; }
    var y = new double[n]; double acc = 0; int W = L; MaxReduction = 0; var pre = new double[n + 1]; for (int i = 0; i < n; i++) pre[i + 1] = pre[i] + env[i];
    for (int i = 0; i < n; i++) { int a = Math.Max(0, i - W / 2), b = Math.Min(n, i + W / 2 + 1); acc = (pre[b] - pre[a]) / (b - a); MaxReduction = Math.Min(MaxReduction, 20 * Math.Log10(acc)); double v = x[i] * g * acc; y[i] = Math.Max(-c, Math.Min(c, v)); } return y; }
  public static void Save(string f, double[] x) { using (var w = new BinaryWriter(File.Create(f))) { int n = x.Length * 2; w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Fs); w.Write(Fs * 2); w.Write((short)2); w.Write((short)16); w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n); foreach (var v in x) w.Write((short)Math.Max(-32768, Math.Min(32767, Math.Round(v * 32768)))); } }
  // --- analysis: repeat lag by normalised waveform correlation (decimated), and 50 ms envelope
  public static string Repeat(double[] x, double minLag) { int D = 16, n = x.Length / D; var d = new double[n]; for (int i = 0; i < n; i++) { double s = 0; for (int k = 0; k < D; k++) s += x[i * D + k]; d[i] = s / D; } double fs = (double)Fs / D; var r = new List<double[]>();
    for (int lag = (int)(minLag * fs); lag < n - (int)(2 * fs); lag++) { double a = 0, b = 0, c = 0; for (int i = 0; i + lag < n; i += 2) { a += d[i] * d[i + lag]; b += d[i] * d[i]; c += d[i + lag] * d[i + lag]; } r.Add(new double[] { lag / fs, a / Math.Sqrt(b * c + 1e-12) }); }
    r.Sort((p, q) => q[1].CompareTo(p[1])); var o = new StringBuilder(); var used = new List<double>(); foreach (var v in r) { bool near = false; foreach (var u in used) if (Math.Abs(u - v[0]) < 0.05) near = true; if (near) continue; used.Add(v[0]); o.AppendFormat(" lag {0:F3}s r={1:F3};", v[0], v[1]); if (used.Count == 4) break; } return o.ToString(); }
  public static string Env(double[] x, double a, double b) { var o = new StringBuilder(); int h = Fs / 20; for (int i = (int)(a * Fs); i + h <= Math.Min(x.Length, (int)(b * Fs)); i += h) { double s = 0; for (int k = 0; k < h; k++) s += x[i + k] * x[i + k]; o.AppendFormat("{0:F2}:{1:F0} ", (double)i / Fs, 10 * Math.Log10(s / h + 1e-12)); } return o.ToString(); }
}
