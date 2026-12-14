using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace XVArena
{
    public enum JumpParameter { Ground, Height, Stance, Skew, Air, Duration, Gap }

    // Use whole millimetres / milliseconds for UI steps. The detector uses metres / seconds.
    public readonly struct JumpRange
    {
        public readonly int Min, Max, Step, Value;
        public JumpRange(float value,int min,int max,int step=10)
        {
            Step=step;
            Min=(int)Math.Ceiling(min/(double)step)*step;
            Max=(int)Math.Floor(max/(double)step)*step;
            Value=(int)Math.Round(value*1000);
        }

        public int Snap(int value) => Math.Max(Min,Math.Min(Max,(int)Math.Round(value/(double)Step)*Step));
        public float Fraction => Max<=Min ? 0 : (float)(Snap(Value)-Min)/(Max-Min);
        public int At(float fraction) => Snap(Min+(int)Math.Round(fraction*(Max-Min)));
    }

    // One live settings object is shared by both detectors and the Inspector.
    public sealed class JumpTuning
    {
        public readonly JumpSettings Values;
        public readonly string FilePath;
        public string Notice { get; private set; } = "Inspector";
        public bool Failed { get; private set; }
        public bool Unsaved { get; private set; }

        public JumpTuning(JumpSettings values,string directory)
        {
            Values=values;
            FilePath=Path.Combine(directory,"jump-settings-v1.json");
        }

        public JumpRange Range(JumpParameter key) => Range(Values,key);

        private static JumpRange Range(JumpSettings s,JumpParameter key)
        {
            int Mm(float n) => (int)Math.Round(n*1000);
            switch(key)
            {
                // Keep at least one step between lift-off and the jump threshold.
                case JumpParameter.Ground: return new JumpRange(s.groundMetres,5,Math.Min(100,Mm(s.jumpMetres)-15),5);
                case JumpParameter.Height: return new JumpRange(s.jumpMetres,Math.Max(20,Mm(s.groundMetres)+15),400,5);
                case JumpParameter.Stance: return new JumpRange(s.stableSeconds,10,600);
                case JumpParameter.Skew: return new JumpRange(s.maxFootSkewSeconds,10,400);
                case JumpParameter.Air: return new JumpRange(s.minAirSeconds,10,Math.Min(500,Mm(s.maxJumpSeconds)-10));
                case JumpParameter.Duration: return new JumpRange(s.maxJumpSeconds,Math.Max(100,Mm(s.minAirSeconds)+10),2000);
                case JumpParameter.Gap: return new JumpRange(s.maxGapSeconds,10,500);
                default: throw new ArgumentOutOfRangeException(nameof(key));
            }
        }

        public bool Set(JumpParameter key,int value)
        {
            var range=Range(key);
            if (range.Max<range.Min) return false;
            int snapped=range.Snap(value);
            if (snapped==range.Value) return false;
            float next=snapped/1000f;
            switch(key)
            {
                case JumpParameter.Ground: Values.groundMetres=next; break;
                case JumpParameter.Height: Values.jumpMetres=next; break;
                case JumpParameter.Stance: Values.stableSeconds=next; break;
                case JumpParameter.Skew: Values.maxFootSkewSeconds=next; break;
                case JumpParameter.Air: Values.minAirSeconds=next; break;
                case JumpParameter.Duration: Values.maxJumpSeconds=next; break;
                case JumpParameter.Gap: Values.maxGapSeconds=next; break;
            }
            Notice="Unsaved";
            Unsaved=true;
            Failed=false;
            return true;
        }

        // Loading and restoring must not replace the reference held by the game.
        private bool Apply(JumpSettings s,bool defaults)
        {
            bool changed=Values.groundMetres!=s.groundMetres || Values.jumpMetres!=s.jumpMetres ||
                Values.stableSeconds!=s.stableSeconds || Values.maxFootSkewSeconds!=s.maxFootSkewSeconds ||
                Values.minAirSeconds!=s.minAirSeconds || Values.maxJumpSeconds!=s.maxJumpSeconds ||
                Values.maxGapSeconds!=s.maxGapSeconds;
            Values.groundMetres=s.groundMetres;
            Values.jumpMetres=s.jumpMetres;
            Values.stableSeconds=s.stableSeconds;
            Values.maxFootSkewSeconds=s.maxFootSkewSeconds;
            Values.minAirSeconds=s.minAirSeconds;
            Values.maxJumpSeconds=s.maxJumpSeconds;
            Values.maxGapSeconds=s.maxGapSeconds;
            Unsaved=defaults;
            Notice=defaults ? "Defaults / unsaved" : "Loaded";
            Failed=false;
            return changed;
        }

        public bool Defaults() => Apply(new JumpSettings(),true);

        private static void ValidateProfile(JumpSettings settings)
        {
            settings.Validate();
            foreach (JumpParameter key in Enum.GetValues(typeof(JumpParameter)))
            {
                var range=Range(settings,key);
                if (range.Value<range.Min || range.Value>range.Max)
                    throw new ArgumentOutOfRangeException(key.ToString());
            }
        }

        private bool Error(string message)
        {
            Notice=message;
            Failed=true;
            return false;
        }

        private static bool FileError(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is SerializationException || e is ArgumentException || e is FormatException || e is OverflowException ||
            e is System.Xml.XmlException;

        public bool Save()
        {
            string temp=FilePath+".tmp";
            try
            {
                ValidateProfile(Values);
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                using (var stream=File.Create(temp))
                    new DataContractJsonSerializer(typeof(JumpSettings)).WriteObject(stream,Values);
                if (File.Exists(FilePath)) File.Replace(temp,FilePath,null);
                else File.Move(temp,FilePath);
                Notice="Saved";
                Unsaved=false;
                Failed=false;
                return true;
            }
            catch (Exception e) when (FileError(e)) { return Error("Save failed"); }
        }

        // Return true only if live thresholds changed. Failed loads never touch the live values.
        public bool Load(bool startup=false)
        {
            if (startup && !File.Exists(FilePath)) return false;
            try
            {
                JumpSettings loaded;
                using (var stream=File.OpenRead(FilePath))
                    loaded=(JumpSettings)new DataContractJsonSerializer(typeof(JumpSettings)).ReadObject(stream);
                if (loaded==null) return Error("Invalid file");
                ValidateProfile(loaded);
                return Apply(loaded,false);
            }
            catch (FileNotFoundException) { return Error("No saved settings"); }
            catch (DirectoryNotFoundException) { return Error("No saved settings"); }
            catch (Exception e) when (FileError(e)) { return Error("Load failed"); }
        }
    }
}
