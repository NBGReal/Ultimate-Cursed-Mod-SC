using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Engine;
using Engine.Audio;
using Engine.Media;

namespace Game {
    // Menu music: every track plays in full, fades in at the start and fades out at the end.
    //
    // Vanilla (MusicManager) swaps to a random track every 40-60 s and starts it part-way through,
    // which is the abrupt cut you hear. This loader
    //   1. picks the tracks itself (shuffled, each track once per round, using every file in Music/),
    //   2. pushes MusicManager's 40-60 s timer away so a track only changes when it ends,
    //   3. fades the playing track in at the start and out for the last few seconds.
    public class UCMModLoader : ModLoader {
        // Tweak these (seconds).
        public const float FadeInSeconds = 4f;
        public const float FadeOutSeconds = 6f;

        readonly List<string> m_bag = [];
        string m_lastTrack;
        string m_currentTrack;
        StreamingSound m_trackedSound;
        double m_trackStart;
        bool m_errorLogged;
        readonly ConcurrentDictionary<string, double> m_durations = new();
        readonly HashSet<string> m_measuring = [];

        public override void __ModInitialize() {
            // Must be registered here, otherwise the hook is never called.
            ModsManager.RegisterHook("MenuPlayMusic", this);
            ModsManager.RegisterHook("DecideLoot", this);
            Window.Frame += OnFrame;
        }

        // ---- Wolf loot ----
        // Chance (0..1) that a dead wolf drops extra dirt, and how many full stacks when it does.
        public const float WolfDirtChance = 0.3f;
        public const int WolfDirtMinStacks = 2;
        public const int WolfDirtMaxStacks = 4;

        readonly Engine.Random m_lootRandom = new();

        // Called when a creature's loot is decided (after its normal loot list was rolled).
        public override void DecideLoot(ComponentLoot componentLoot, List<BlockDropValue> dropValues) {
            // Spawned wolves use the templates "Wolf_Gray" and "Wolf_Coyote" (the plain "Wolf"
            // template is only their shared base), so match every template named Wolf or Wolf_*.
            // Werewolves ("Werewolf") are a separate creature and are not matched.
            string template = componentLoot.Entity.ValuesDictionary.DatabaseObject.Name;
            if (!(template == "Wolf" || template.StartsWith("Wolf_"))
                || !m_lootRandom.Bool(WolfDirtChance)) {
                return;
            }
            int dirt = Terrain.MakeBlockValue(DirtBlock.Index);
            int stackSize = BlocksManager.Blocks[DirtBlock.Index].GetMaxStacking(dirt);
            int stacks = m_lootRandom.Int(WolfDirtMinStacks, WolfDirtMaxStacks);
            for (int i = 0; i < stacks; i++) {
                dropValues.Add(new BlockDropValue { Value = dirt, Count = stackSize });
            }
        }

        // Called by MusicManager whenever the menu wants a new track.
        public override void MenuPlayMusic(out string contentMusicPath) {
            string track = NextTrack();
            m_currentTrack = track;
            contentMusicPath = track ?? string.Empty; // empty = fall back to the vanilla random pick
        }

        string NextTrack() {
            if (m_bag.Count == 0) {
                List<string> all = ContentManager.List("Music")
                    .Where(c => IsAudio(c.ContentSuffix))
                    .Select(c => c.ContentPath)
                    .Distinct()
                    .ToList();
                if (all.Count == 0) {
                    return null;
                }
                for (int i = all.Count - 1; i > 0; i--) { // Fisher-Yates shuffle
                    int j = System.Random.Shared.Next(i + 1);
                    (all[i], all[j]) = (all[j], all[i]);
                }
                // Tracks are taken from the end, so make sure the new round doesn't open with the last track.
                if (all.Count > 1 && all[^1] == m_lastTrack) {
                    (all[0], all[^1]) = (all[^1], all[0]);
                }
                m_bag.AddRange(all);
            }
            string track = m_bag[^1];
            m_bag.RemoveAt(m_bag.Count - 1);
            m_lastTrack = track;
            return track;
        }

        static bool IsAudio(string suffix) {
            switch ((suffix ?? string.Empty).TrimStart('.').ToLowerInvariant()) {
                case "ogg":
                case "mp3":
                case "wav":
                case "flac": return true;
                default: return false;
            }
        }

        void OnFrame() {
            try {
                UpdateMusic();
            }
            catch (Exception e) {
                if (!m_errorLogged) {
                    m_errorLogged = true;
                    Log.Warning($"UCM music fade error: {e}");
                }
            }
        }

        void UpdateMusic() {
            if (MusicManager.CurrentMix != MusicManager.Mix.Menu) {
                m_trackedSound = null;
                return;
            }
            // Vanilla re-arms this 40-60 s timer every time it starts a track. Pushing it away means the
            // only thing that changes the track is the track ending (MusicManager's "!IsPlaying" check).
            MusicManager.m_nextSongTime = double.MaxValue;

            StreamingSound sound = MusicManager.m_sound;
            if (sound == null
                || !MusicManager.IsPlaying) {
                m_trackedSound = null;
                return;
            }
            if (!ReferenceEquals(sound, m_trackedSound)) { // a new track just started
                m_trackedSound = sound;
                m_trackStart = Time.FrameStartTime;
                StartMeasuring(m_currentTrack);
            }

            double elapsed = Time.FrameStartTime - m_trackStart;
            float factor = MathUtils.Saturate((float)(elapsed / FadeInSeconds));
            if (m_currentTrack != null
                && m_durations.TryGetValue(m_currentTrack, out double length)) {
                factor = Math.Min(factor, MathUtils.Saturate((float)((length - elapsed) / FadeOutSeconds)));
            }
            factor = factor * factor * (3f - 2f * factor); // smoothstep, gentler than a straight line
            sound.Volume = MusicManager.Volume * factor;
        }

        // Works out how long a track is by decoding a private copy of it on a background thread.
        // (Position/length units differ between ogg, flac, mp3 and wav, so counting the decoded
        // 16-bit samples is the only way that is right for every format.)
        void StartMeasuring(string track) {
            if (track == null
                || m_durations.ContainsKey(track)
                || !m_measuring.Add(track)) {
                return;
            }
            StreamingSource probe;
            try {
                probe = ContentManager.Get<StreamingSource>(track).Duplicate();
            }
            catch {
                return;
            }
            Task.Run(
                () => {
                    try {
                        byte[] buffer = new byte[1 << 16];
                        long total = 0;
                        int read;
                        while ((read = probe.Read(buffer, 0, buffer.Length)) > 0) {
                            total += read;
                        }
                        double seconds = total / (double)(probe.SamplingFrequency * probe.ChannelsCount * 2);
                        if (seconds > 0) {
                            m_durations[track] = seconds;
                        }
                    }
                    catch (Exception e) {
                        Log.Warning($"UCM could not measure \"{track}\": {e.Message}");
                    }
                    finally {
                        probe.Dispose();
                    }
                }
            );
        }
    }
}
