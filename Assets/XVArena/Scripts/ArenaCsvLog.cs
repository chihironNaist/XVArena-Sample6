using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace XVArena
{
    // Records software events, NOT actual projector light onset or synchronized VICON time.
    public sealed class ArenaCsvLog : IDisposable
    {
        public const string Header = "session_id,condition_id,event_seq,event_type,player_id,tile_id,action_id,crystal_id,source,monotonic_s,session_elapsed_s,scheduled_monotonic_s,scheduled_delay_s,unity_frame,utc_iso,world_x,world_z,score_p1,score_p2,vicon_frame,vicon_time_s,detail";
        private readonly string session;
        private readonly string condition;
        private readonly double start;
        private readonly Queue<string> lines = new Queue<string>();
        private readonly StreamWriter writer;
        private long sequence;
        public string FilePath { get; private set; }
        public string LastError { get; private set; }

        public ArenaCsvLog(string directory, double startedAt, string conditionId="mouse_keyboard_red_cracks_v0_5")
        {
            condition=conditionId;
            start = startedAt;
            session = DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ") + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
            Directory.CreateDirectory(directory);
            FilePath = Path.Combine(directory, "star_harvest_" + session + ".csv");
            writer = new StreamWriter(FilePath, false, new UTF8Encoding(true));
            writer.WriteLine(Header); writer.Flush();
        }

        public static string Escape(string value)
        {
            value = value ?? "";
            return value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0 ? value : "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        private static string N(double n) { return n.ToString("F6", CultureInfo.InvariantCulture); }

        public void Record(ArenaEvent e, int unityFrame, double x, double z, int score1, int score2,
                           long? viconFrame=null, double? viconTime=null)
        {
            if (LastError != null) return;
            string[] fields = {
                session, condition, (++sequence).ToString(), e.Type,
                e.Player < 0 ? "" : (e.Player + 1).ToString(), e.Cell.X < 0 ? "" : e.Cell.ToString(),
                e.ActionId == 0 ? "" : e.ActionId.ToString(), e.CrystalId == 0 ? "" : e.CrystalId.ToString(), e.Source,
                N(e.Time), N(e.Time - start), e.ScheduledAt == 0 ? "" : N(e.ScheduledAt),
                e.Type == "stomp_requested" ? N(e.ScheduledAt - e.Time) : "", unityFrame.ToString(),
                DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture), N(x), N(z), score1.ToString(), score2.ToString(),
                viconFrame?.ToString(CultureInfo.InvariantCulture) ?? "", viconTime.HasValue ? N(viconTime.Value) : "", e.Detail
            };
            for (int i = 0; i < fields.Length; i++) fields[i] = Escape(fields[i]);
            lines.Enqueue(string.Join(",", fields));
        }

        public void Flush()
        {
            if (LastError != null) return;
            try { while (lines.Count > 0) writer.WriteLine(lines.Dequeue()); writer.Flush(); }
            catch (IOException ex) { LastError = ex.Message; lines.Clear(); }
            catch (UnauthorizedAccessException ex) { LastError = ex.Message; lines.Clear(); }
        }
        public void Dispose() { Flush(); writer.Dispose(); }
    }
}
