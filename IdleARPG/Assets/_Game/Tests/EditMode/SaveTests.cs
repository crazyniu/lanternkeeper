using System;
using System.IO;
using System.Linq;
using Lanternkeeper.Sim;
using Lanternkeeper.View;
using NUnit.Framework;

namespace Lanternkeeper.Tests
{
    public class SaveTests
    {
        string _dir;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "lk-save-tests-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        static SimWorld Played(int seed, int ticks)
        {
            var w = new SimWorld(seed);
            for (int i = 0; i < ticks; i++) w.Tick();
            return w;
        }

        [Test]
        public void Roundtrip_preserves_hero_and_bag()
        {
            var a = Played(55, 3000);
            Assert.That(SaveSystem.TryDecode(SaveSystem.Encode(a.ToSave()), out var data), Is.True);
            var b = SimWorld.FromSave(data);

            Assert.That(b.Hero.Level, Is.EqualTo(a.Hero.Level));
            Assert.That(b.Hero.Xp, Is.EqualTo(a.Hero.Xp));
            Assert.That(b.FloorIndex, Is.EqualTo(a.FloorIndex));
            Assert.That(b.Bag.Items.Select(i => i.Uid), Is.EqualTo(a.Bag.Items.Select(i => i.Uid)));
            Assert.That(b.Bag.AshShards, Is.EqualTo(a.Bag.AshShards));
            for (int s = 0; s < 9; s++)
                Assert.That(b.Hero.Gear.Spots[s]?.Uid, Is.EqualTo(a.Hero.Gear.Spots[s]?.Uid), $"spot {s}");
            Assert.That(b.Hero.Stats.Damage, Is.EqualTo(a.Hero.Stats.Damage).Within(1e-4f));
            Assert.That(b.Hero.Stats.MaxHp, Is.EqualTo(a.Hero.Stats.MaxHp).Within(1e-4f));
            Assert.That(b.Hero.Derived.Essences, Is.EquivalentTo(a.Hero.Derived.Essences));
        }

        [Test]
        public void Loaded_world_continues_the_same_loot_stream()
        {
            var a = Played(56, 1200);
            var b = SimWorld.FromSave(a.ToSave());
            for (int i = 0; i < 20; i++)
                Assert.That(b.DropItem(new Vec2(1, 1), Rarity.Common).Name, Is.EqualTo(a.DropItem(new Vec2(1, 1), Rarity.Common).Name));
        }

        [Test]
        public void Corrupt_main_falls_back_to_backup()
        {
            var sys = new SaveSystem(_dir);
            var w = Played(57, 600);
            sys.Save(w.ToSave(), DateTime.UtcNow, rotateBackup: false);
            int savedLevel = w.Hero.Level;
            for (int i = 0; i < 1200; i++) w.Tick();
            sys.Save(w.ToSave(), DateTime.UtcNow, rotateBackup: true); // previous becomes bak1

            var main = Path.Combine(_dir, SaveSystem.MainFile);
            File.WriteAllText(main, File.ReadAllText(main).Replace("\"Level\\\":", "\"Level\\\":9")); // tamper: checksum no longer matches

            var loaded = sys.Load(out var source);
            Assert.That(loaded, Is.Not.Null);
            Assert.That(source, Is.EqualTo("save.bak1.json"));
            Assert.That(loaded.Level, Is.EqualTo(savedLevel));
        }

        [Test]
        public void Character_save_preview_uses_backup_without_changing_files()
        {
            var sys = new SaveSystem(_dir);
            var save = new SimWorld(58).ToSave();
            save.Level = 23;
            var utc = DateTime.UtcNow;
            sys.Save(save, utc, rotateBackup: false);
            sys.Save(save, utc, rotateBackup: true);
            string main = Path.Combine(_dir, SaveSystem.MainFile);
            File.WriteAllText(main, "corrupt main");
            var preview = SaveSystem.LoadExisting(_dir, out var source, out var result);
            Assert.That(result, Is.EqualTo(SaveSystem.LoadResult.Loaded));
            Assert.That(source, Is.EqualTo("save.bak1.json"));
            Assert.That(preview.Level, Is.EqualTo(23));
            Assert.That(File.ReadAllText(main), Is.EqualTo("corrupt main"));
        }

        [Test]
        public void Character_save_preview_does_not_create_an_unplayed_slot()
        {
            var preview = SaveSystem.LoadExisting(_dir, out _, out var result);
            Assert.That(preview, Is.Null);
            Assert.That(result, Is.EqualTo(SaveSystem.LoadResult.NoSave));
            Assert.That(Directory.Exists(_dir), Is.False);
        }

        [Test]
        public void Rotating_after_backup_recovery_preserves_the_last_good_backup()
        {
            var sys = new SaveSystem(_dir);
            var now = DateTime.UtcNow;
            var save = new SimWorld(58).ToSave();
            sys.Save(save, now, false);
            sys.Save(save, now, true);
            var main = Path.Combine(_dir, SaveSystem.MainFile);
            var backup = Path.Combine(_dir, "save.bak1.json");
            string good = File.ReadAllText(backup);
            File.WriteAllText(main, "corrupt main");
            var recovered = sys.Load(out var source);
            Assert.That(source, Is.EqualTo("save.bak1.json"));
            sys.Save(recovered, now, true);
            Assert.That(File.ReadAllText(backup), Is.EqualTo(good));
        }

        [Test]
        public void Newer_main_does_not_load_an_older_backup_as_if_it_were_current()
        {
            var sys = new SaveSystem(_dir);
            var now = DateTime.UtcNow;
            var save = new SimWorld(59).ToSave();
            sys.Save(save, now, false);
            save.Version++;
            sys.Save(save, now, true);

            Assert.That(sys.Load(out var source, out var result), Is.Null);
            Assert.That(result, Is.EqualTo(SaveSystem.LoadResult.NewerVersion));
            Assert.That(source, Is.EqualTo(SaveSystem.MainFile));
            Assert.That(File.ReadAllText(Path.Combine(_dir, SaveSystem.MainFile)), Is.EqualTo(SaveSystem.Encode(save)));
        }

        [Test]
        public void A_second_quarantine_at_the_same_time_keeps_both_originals()
        {
            var sys = new SaveSystem(_dir);
            string main = Path.Combine(_dir, SaveSystem.MainFile);
            var now = DateTime.UtcNow;
            File.WriteAllText(main, "first");
            var first = sys.Quarantine(now);
            File.WriteAllText(main, "second");
            var second = sys.Quarantine(now);
            Assert.That(first, Is.Not.EqualTo(second));
            Assert.That(File.ReadAllText(Path.Combine(first, SaveSystem.MainFile)), Is.EqualTo("first"));
            Assert.That(File.ReadAllText(Path.Combine(second, SaveSystem.MainFile)), Is.EqualTo("second"));
        }

        [Test]
        public void Garbage_file_is_rejected_and_nothing_valid_returns_null()
        {
            var sys = new SaveSystem(_dir);
            File.WriteAllText(Path.Combine(_dir, SaveSystem.MainFile), "not json at all {");
            Assert.That(sys.Load(out _), Is.Null);
        }

        [Test]
        public void Missing_fields_keep_their_defaults()
        {
            // An old file without Filter / AutoEquip: decoding must fall back to the defaults.
            var d = UnityEngine.JsonUtility.FromJson<SaveData>("{\"Seed\":3,\"Level\":4}");
            Assert.That(d.Level, Is.EqualTo(4));
            Assert.That(d.Filter, Is.EqualTo((int)FilterPreset.Normal));
            Assert.That(d.AutoEquip, Is.True);
            Assert.That(d.NextItemUid, Is.EqualTo(1));
        }

        [Test]
        public void Saved_time_is_recorded()
        {
            var sys = new SaveSystem(_dir);
            var t = new DateTime(2026, 11, 19, 3, 0, 0, DateTimeKind.Utc);
            sys.Save(new SimWorld(1).ToSave(), t, false);
            Assert.That(sys.Load(out _).SavedAtUnix, Is.EqualTo(new DateTimeOffset(t).ToUnixTimeSeconds()));
        }
    }
}
