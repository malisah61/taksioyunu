using System;
using System.IO;
using Taksi.Core;
using UnityEngine;

namespace Taksi
{
    /// <summary>JSON kayıt: önce geçici dosyaya yazar, sonra yerine taşır; önceki kayıt .bak olarak durur.</summary>
    public sealed class SaveService
    {
        private readonly string _path, _tmp, _bak;

        public SaveService(string file = "taksi_kayit.json")
        {
            _path = Path.Combine(Application.persistentDataPath, file);
            _tmp = _path + ".tmp";
            _bak = _path + ".bak";
        }

        public bool Exists => File.Exists(_path) || File.Exists(_bak);

        public SaveData Load()
        {
            var d = Read(_path) ?? Read(_bak);
            return d == null ? SaveData.CreateNew() : SaveMigrator.Migrate(d);
        }

        public void Save(SaveData d)
        {
            try
            {
                File.WriteAllText(_tmp, JsonUtility.ToJson(d));
                if (File.Exists(_path))
                {
                    if (File.Exists(_bak)) File.Delete(_bak);
                    File.Move(_path, _bak);
                }
                File.Move(_tmp, _path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Kayıt] Yazılamadı: " + e.Message);
            }
        }

        public void Delete()
        {
            foreach (var p in new[] { _path, _tmp, _bak })
            {
                try { if (File.Exists(p)) File.Delete(p); }
                catch (Exception e) { Debug.LogWarning("[Kayıt] Silinemedi: " + e.Message); }
            }
        }

        private static SaveData Read(string p)
        {
            try
            {
                if (!File.Exists(p)) return null;
                var json = File.ReadAllText(p);
                return string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<SaveData>(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Kayıt] Okunamadı (" + Path.GetFileName(p) + "): " + e.Message);
                return null;
            }
        }
    }
}
