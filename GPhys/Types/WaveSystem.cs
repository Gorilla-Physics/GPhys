// GPhys - Gorilla Physics
// The experience Gorilla Tag was meant to be
//
// Copyright (C) 2024-2026  Rhosyn Celyn
// Lambda Reclamation / GPhys Team
// https://github.com/Gorilla-Physics
//
// This file is part of GPhys and is licensed under the GPhys License.
//
// You must provide full credit to "Rhosyn Celyn" and the "Lambda Reclamation / GPhys Team"
// wherever this code or assets are used, distributed, or modified.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND.
// See the GPhys License for details.

using System;
using System.Collections.Generic;
using System.Linq;

namespace GPhys.Types
{
    public static class WaveSystem
    {
        public enum WaveType
        {
            Sine,
            Square,
            Triangle,
            Sawtooth,
            Pulse,
            Noise,
            Custom
        }

        public enum ModulationType
        {
            None,
            AmplitudeModulation,
            FrequencyModulation,
            PhaseModulation
        }

        public class WaveBuilder
        {
            private WaveType _waveType = WaveType.Sine;
            private double _amplitude = 1.0;
            private double _frequency = 1.0;
            private double _phase = 0.0;
            private double _offset = 0.0;
            private double _dutyCycle = 0.5;
            private Func<double, double> _customFunction;
            private List<(WaveBuilder wave, double weight)> _compositeWaves = new();
            private ModulationType _modulationType = ModulationType.None;
            private WaveBuilder _modulationSource;
            private double _modulationDepth = 0.5;

            public Random RandomInstance = new Random();

            public WaveBuilder Type(WaveType type)
            {
                _waveType = type;
                return this;
            }

            public WaveBuilder Amplitude(double amplitude)
            {
                _amplitude = amplitude;
                return this;
            }

            public WaveBuilder Frequency(double frequency)
            {
                _frequency = frequency;
                return this;
            }

            public WaveBuilder Phase(double phase)
            {
                _phase = phase;
                return this;
            }

            public WaveBuilder Offset(double offset)
            {
                _offset = offset;
                return this;
            }

            public WaveBuilder DutyCycle(double dutyCycle)
            {
                _dutyCycle = Math.Clamp(dutyCycle, 0.0, 1.0);
                return this;
            }

            public WaveBuilder Custom(Func<double, double> function)
            {
                _waveType = WaveType.Custom;
                _customFunction = function;
                return this;
            }

            public WaveBuilder AddWave(WaveBuilder wave, double weight = 1.0)
            {
                _compositeWaves.Add((wave, weight));
                return this;
            }

            public WaveBuilder ModulateAmplitude(WaveBuilder modulationSource, double depth = 0.5)
            {
                _modulationType = ModulationType.AmplitudeModulation;
                _modulationSource = modulationSource;
                _modulationDepth = Math.Clamp(depth, 0.0, 1.0);
                return this;
            }

            public WaveBuilder ModulateFrequency(WaveBuilder modulationSource, double depth = 0.5)
            {
                _modulationType = ModulationType.FrequencyModulation;
                _modulationSource = modulationSource;
                _modulationDepth = depth;
                return this;
            }

            public WaveBuilder ModulatePhase(WaveBuilder modulationSource, double depth = 0.5)
            {
                _modulationType = ModulationType.PhaseModulation;
                _modulationSource = modulationSource;
                _modulationDepth = depth;
                return this;
            }

            public double Sample(double time)
            {
                double result = 0.0;

                if (_compositeWaves.Any())
                {
                    double totalWeight = _compositeWaves.Sum(w => w.weight);
                    foreach (var (wave, weight) in _compositeWaves)
                    {
                        result += wave.Sample(time) * (weight / totalWeight);
                    }
                }
                else
                {
                    result = GenerateBaseWave(time);
                }

                return result + _offset;
            }

            private double GenerateBaseWave(double time)
            {
                double amplitude = _amplitude;
                double frequency = _frequency;
                double phase = _phase;

                if (_modulationType != ModulationType.None && _modulationSource != null)
                {
                    double modValue = _modulationSource.Sample(time);
                    switch (_modulationType)
                    {
                        case ModulationType.AmplitudeModulation:
                            amplitude *= (1.0 + _modulationDepth * modValue);
                            break;
                        case ModulationType.FrequencyModulation:
                            frequency += _modulationDepth * modValue * frequency;
                            break;
                        case ModulationType.PhaseModulation:
                            phase += _modulationDepth * modValue;
                            break;
                    }
                }

                return _waveType switch
                {
                    WaveType.Sine => amplitude * Math.Sin(2 * Math.PI * frequency * time + phase),
                    WaveType.Square => amplitude * Math.Sign(Math.Sin(2 * Math.PI * frequency * time + phase)),
                    WaveType.Triangle => (2 * amplitude / Math.PI) * Math.Asin(Math.Sin(2 * Math.PI * frequency * time + phase)),
                    WaveType.Sawtooth => (2 * amplitude / Math.PI) * (Math.PI * frequency * (time + phase / (2 * Math.PI * frequency)) % (2 * Math.PI) - Math.PI),
                    WaveType.Pulse => GeneratePulse(amplitude, frequency, phase, time),
                    WaveType.Noise => amplitude * (2 * RandomInstance.NextDouble() - 1),
                    WaveType.Custom => _customFunction?.Invoke(time) ?? 0.0,
                    _ => 0.0
                };
            }

            private double GeneratePulse(double amplitude, double frequency, double phase, double time)
            {
                double cycle = (frequency * time + phase / (2 * Math.PI)) % 1.0;
                return cycle < _dutyCycle ? amplitude : -amplitude;
            }

            public double[] Sample(double startTime, double endTime, int sampleCount)
            {
                var samples = new double[sampleCount];
                double timeStep = (endTime - startTime) / (sampleCount - 1);

                for (int i = 0; i < sampleCount; i++)
                {
                    samples[i] = Sample(startTime + i * timeStep);
                }

                return samples;
            }

            public WaveBuilder Clone()
            {
                var clone = new WaveBuilder()
                    .Type(_waveType)
                    .Amplitude(_amplitude)
                    .Frequency(_frequency)
                    .Phase(_phase)
                    .Offset(_offset)
                    .DutyCycle(_dutyCycle);

                if (_customFunction != null)
                    clone._customFunction = _customFunction;

                foreach (var (wave, weight) in _compositeWaves)
                    clone.AddWave(wave.Clone(), weight);

                return clone;
            }
        }

        public class WavePresets
        {
            public static WaveBuilder PureSine(double frequency = 1.0, double amplitude = 1.0)
                => new WaveBuilder().Type(WaveType.Sine).Frequency(frequency).Amplitude(amplitude);

            public static WaveBuilder Bass(double frequency = 60.0)
                => new WaveBuilder().Type(WaveType.Sine).Frequency(frequency).Amplitude(0.8);

            public static WaveBuilder Chord(params double[] frequencies)
            {
                var chord = new WaveBuilder();
                foreach (var freq in frequencies)
                    chord.AddWave(PureSine(freq), 1.0 / frequencies.Length);
                return chord;
            }

            public static WaveBuilder Vibrato(double carrierFreq, double vibratoRate = 5.0, double depth = 0.1)
                => PureSine(carrierFreq).ModulateFrequency(PureSine(vibratoRate), depth);

            public static WaveBuilder Tremolo(double carrierFreq, double tremoloRate = 5.0, double depth = 0.3)
                => PureSine(carrierFreq).ModulateAmplitude(PureSine(tremoloRate), depth);

            public static WaveBuilder WhiteNoise(double amplitude = 1.0)
                => new WaveBuilder().Type(WaveType.Noise).Amplitude(amplitude);

            public static WaveBuilder PWM(double frequency, double modulationRate = 0.5)
            {
                var pwm = new WaveBuilder().Type(WaveType.Pulse).Frequency(frequency);
                var modulator = PureSine(modulationRate).Amplitude(0.4).Offset(0.5);
                return pwm;
            }
        }

        public class WaveAnalyzer
        {
            public static double RMS(double[] samples)
            {
                return Math.Sqrt(samples.Sum(s => s * s) / samples.Length);
            }

            public static double Peak(double[] samples)
            {
                return samples.Max(Math.Abs);
            }

            public static double Average(double[] samples)
            {
                return samples.Average();
            }

            public static (double min, double max) Range(double[] samples)
            {
                return (samples.Min(), samples.Max());
            }

            public static double[] FindPeaks(double[] samples, double threshold = 0.5)
            {
                var peaks = new List<double>();
                for (int i = 1; i < samples.Length - 1; i++)
                {
                    if (samples[i] > samples[i - 1] && samples[i] > samples[i + 1] && samples[i] > threshold)
                        peaks.Add(samples[i]);
                }
                return peaks.ToArray();
            }
        }

        public class WaveProcessor
        {
            public static double[] Normalize(double[] samples, double targetPeak = 1.0)
            {
                double currentPeak = WaveAnalyzer.Peak(samples);
                if (currentPeak == 0) return samples;

                double scale = targetPeak / currentPeak;
                return samples.Select(s => s * scale).ToArray();
            }

            public static double[] Clip(double[] samples, double min = -1.0, double max = 1.0)
            {
                return samples.Select(s => Math.Clamp(s, min, max)).ToArray();
            }

            public static double[] FadeIn(double[] samples, double duration)
            {
                int fadeLength = (int)(samples.Length * Math.Clamp(duration, 0.0, 1.0));
                var result = new double[samples.Length];

                for (int i = 0; i < samples.Length; i++)
                {
                    double fade = i < fadeLength ? (double)i / fadeLength : 1.0;
                    result[i] = samples[i] * fade;
                }

                return result;
            }

            public static double[] FadeOut(double[] samples, double duration)
            {
                int fadeLength = (int)(samples.Length * Math.Clamp(duration, 0.0, 1.0));
                var result = new double[samples.Length];

                for (int i = 0; i < samples.Length; i++)
                {
                    double fade = i >= samples.Length - fadeLength
                        ? (double)(samples.Length - i) / fadeLength
                        : 1.0;
                    result[i] = samples[i] * fade;
                }

                return result;
            }

            public static double[] Interpolate(double[] samples, int newLength)
            {
                var result = new double[newLength];
                double ratio = (double)(samples.Length - 1) / (newLength - 1);

                for (int i = 0; i < newLength; i++)
                {
                    double pos = i * ratio;
                    int index = (int)pos;
                    double fraction = pos - index;

                    if (index >= samples.Length - 1)
                        result[i] = samples[samples.Length - 1];
                    else
                        result[i] = samples[index] * (1 - fraction) + samples[index + 1] * fraction;
                }

                return result;
            }
        }

        public static WaveBuilder Create() => new WaveBuilder();

        public static WavePresets Presets => new WavePresets();

        public static WaveAnalyzer Analyzer => new WaveAnalyzer();

        public static WaveProcessor Processor => new WaveProcessor();
    }
}
