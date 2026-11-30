#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
using Object = UnityEngine.Object;

namespace Survival.Unity
{
    /// <summary>
    /// The one door the runtime uses to read project files by "Assets/..." path (models, clips, avatars, textures, and the
    /// raw JSON / PNG the hub, runner and battle parse). In the Editor it is exactly AssetDatabase / System.IO (same
    /// results as before) and records every path asked for, so the player bake can include it. In a player build
    /// (Android, iOS, desktop) it reads the baked <see cref="PlayerAssetRegistry"/> from Resources; AssetDatabase and
    /// Application.dataPath files do not exist there.
    /// </summary>
    public static class PlayerAssets
    {
#if UNITY_EDITOR
        /// <summary>Editor only: every existing path a runtime read touched (normalized "Assets/..."), true = raw file.</summary>
        public static event Action<string, bool>? Requested;
#endif

        private static PlayerAssetRegistry? _registry;
        private static bool _registryTried;
        private static IReadOnlyList<PlayerAssetRegistry> _overlays = Array.Empty<PlayerAssetRegistry>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _registry = null;
            _registryTried = false;
            _overlays = Array.Empty<PlayerAssetRegistry>();
            TextFilter = null;
            Missing.Clear();
        }

        /// <summary>
        /// Over-the-air content (Ota.OtaContentUpdater): registries loaded from downloaded Addressables bundles. Consulted
        /// before the baked registry (and before AssetDatabase in the Editor), so a published content update replaces
        /// what the build carries path by path; anything they lack falls through to the bundled copy.
        /// </summary>
        public static void SetOverlays(IReadOnlyList<PlayerAssetRegistry>? overlays)
        {
            _overlays = overlays ?? Array.Empty<PlayerAssetRegistry>();
            Missing.Clear();
        }

        public static int OverlayCount => _overlays.Count;

        /// <summary>
        /// Rewrites raw text as it is read: (path, text) to text. Set by Ota.OtaBoot to the remote balance patches the
        /// free-pace guard accepted; null = files as baked.
        /// </summary>
        public static Func<string, string, string>? TextFilter { get; set; }

        private static PlayerAssetRegistry.AssetEntry? OverlayAsset(string path)
        {
            if (_overlays.Count == 0)
            {
                return null;
            }

            var n = Normalize(path);
            foreach (var o in _overlays)
            {
                var e = o != null ? o.FindAsset(n) : null;
                if (e != null)
                {
                    return e;
                }
            }

            return null;
        }

        private static TextAsset? OverlayFile(string path)
        {
            if (_overlays.Count == 0)
            {
                return null;
            }

            var n = Normalize(path);
            foreach (var o in _overlays)
            {
                var t = o != null ? o.FindFile(n) : null;
                if (t != null)
                {
                    return t;
                }
            }

            return null;
        }

        private static bool OverlayDirectory(string path)
        {
            var n = Normalize(path).TrimEnd('/');
            foreach (var o in _overlays)
            {
                if (o != null && o.HasDirectory(n))
                {
                    return true;
                }
            }

            return false;
        }

        private static T? FromEntry<T>(PlayerAssetRegistry.AssetEntry entry) where T : Object
        {
            if (entry.Main is T main)
            {
                return main;
            }

            foreach (var sub in entry.Subs)
            {
                if (sub is T t)
                {
                    return t;
                }
            }

            return null;
        }
        private static readonly HashSet<string> Missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// "Assets/..." with forward slashes. Accepts an "Assets/" path, a path under Application.dataPath, or an absolute
        /// path that contains "/Assets/" under the current directory (the Editor's Directory.GetCurrentDirectory fallback).
        /// </summary>
        public static string Normalize(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "";
            }

            var p = path.Replace('\\', '/');
            var data = (Application.dataPath ?? "").Replace('\\', '/').TrimEnd('/');
            if (data.Length > 0 && p.StartsWith(data + "/", StringComparison.OrdinalIgnoreCase))
            {
                return Collapse("Assets/" + p.Substring(data.Length + 1));
            }

            if (p.StartsWith("Assets/", StringComparison.Ordinal))
            {
                return Collapse(p);
            }

            var cwd = SafeCwd();
            if (cwd.Length > 0 && p.StartsWith(cwd + "/Assets/", StringComparison.OrdinalIgnoreCase))
            {
                return Collapse(p.Substring(cwd.Length + 1));
            }

#if !UNITY_EDITOR
            // A player has no project folder: "<anything>/Assets/x" built from a guessed repo root still means "Assets/x".
            var marker = p.IndexOf("/Assets/", StringComparison.Ordinal);
            if (marker >= 0)
            {
                return Collapse(p.Substring(marker + 1));
            }
#endif
            return Collapse(p);
        }

        public static T? Load<T>(string assetPath) where T : Object
        {
            var overlay = OverlayAsset(assetPath);
            if (overlay != null)
            {
                var hit = FromEntry<T>(overlay);
                if (hit != null)
                {
                    return hit;
                }
            }

#if UNITY_EDITOR
            var asset = AssetDatabase.LoadAssetAtPath<T>(assetPath);
            if (asset != null)
            {
                Note(assetPath, false);
            }

            return asset;
#else
            var entry = Registry()?.FindAsset(Normalize(assetPath));
            if (entry == null)
            {
                Miss(assetPath);
                return null;
            }

            if (entry.Main is T main)
            {
                return main;
            }

            foreach (var sub in entry.Subs)
            {
                if (sub is T t)
                {
                    return t;
                }
            }

            return null;
#endif
        }

        public static Object[] LoadAll(string assetPath)
        {
            var overlay = OverlayAsset(assetPath);
            if (overlay != null)
            {
                var overlayAll = new List<Object>(overlay.Subs.Length + 1);
                if (overlay.Main != null)
                {
                    overlayAll.Add(overlay.Main);
                }

                foreach (var sub in overlay.Subs)
                {
                    if (sub != null)
                    {
                        overlayAll.Add(sub);
                    }
                }

                return overlayAll.ToArray();
            }

#if UNITY_EDITOR
            var all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (all != null && all.Length > 0)
            {
                Note(assetPath, false);
            }

            return all ?? Array.Empty<Object>();
#else
            var entry = Registry()?.FindAsset(Normalize(assetPath));
            if (entry == null)
            {
                Miss(assetPath);
                return Array.Empty<Object>();
            }

            var list = new List<Object>(entry.Subs.Length + 1);
            if (entry.Main != null)
            {
                list.Add(entry.Main);
            }

            foreach (var sub in entry.Subs)
            {
                if (sub != null)
                {
                    list.Add(sub);
                }
            }

            return list.ToArray();
#endif
        }

        /// <summary>True when an imported asset (model, texture) is at <paramref name="assetPath"/>: File.Exists in the
        /// Editor, a baked asset entry in a player.</summary>
        public static bool AssetFileExists(string assetPath)
        {
            if (OverlayAsset(assetPath) != null)
            {
                return true;
            }

#if UNITY_EDITOR
            var ok = File.Exists(assetPath);
            if (ok)
            {
                Note(assetPath, false);
            }

            return ok;
#else
            return Registry()?.FindAsset(Normalize(assetPath)) != null;
#endif
        }

        public static bool FileExists(string path)
        {
            if (OverlayFile(path) != null)
            {
                return true;
            }

#if UNITY_EDITOR
            var ok = File.Exists(path);
            if (ok)
            {
                Note(path, true);
            }

            return ok;
#else
            return Registry()?.HasFile(Normalize(path)) ?? false;
#endif
        }

        public static bool DirectoryExists(string path)
        {
            if (_overlays.Count > 0 && OverlayDirectory(path))
            {
                return true;
            }

#if UNITY_EDITOR
            return Directory.Exists(path);
#else
            return Registry()?.HasDirectory(Normalize(path).TrimEnd('/')) ?? false;
#endif
        }

        public static byte[] ReadAllBytes(string path)
        {
            var overlay = OverlayFile(path);
            if (overlay != null)
            {
                return overlay.bytes;
            }

#if UNITY_EDITOR
            var bytes = File.ReadAllBytes(path);
            Note(path, true);
            return bytes;
#else
            var data = Registry()?.FindFile(Normalize(path));
            if (data == null)
            {
                Miss(path);
                throw new FileNotFoundException("Not in the player asset bake: " + Normalize(path), path);
            }

            return data.bytes;
#endif
        }

        public static string ReadAllText(string path)
        {
            var text = ReadAllTextRaw(path);
            var filter = TextFilter;
            return filter != null ? filter(path, text) : text;
        }

        private static string ReadAllTextRaw(string path)
        {
            var overlay = OverlayFile(path);
            if (overlay != null)
            {
                return DecodeUtf8(overlay.bytes);
            }

#if UNITY_EDITOR
            var text = File.ReadAllText(path);
            Note(path, true);
            return text;
#else
            return DecodeUtf8(ReadAllBytes(path));
#endif
        }

        public static string[] ReadAllLines(string path)
        {
            var text = ReadAllText(path);
            var lines = text.Split('\n');
            var count = lines.Length;
            if (count > 0 && lines[count - 1].Length == 0)
            {
                count--;
            }

            var result = new string[count];
            for (var i = 0; i < count; i++)
            {
                result[i] = lines[i].TrimEnd('\r');
            }

            return result;
        }

        /// <summary>The baked registry, or null in the Editor before a bake / in a player built without one.</summary>
        /// <summary>
        /// Player builds: load the baked registry with Resources.LoadAsync so its dependencies (every baked model, clip,
        /// texture and sound) stream in on the loading thread while the splash keeps drawing, instead of one synchronous
        /// Resources.Load on the first read (a black screen of several seconds on a phone). Progress 0..1. The Editor reads
        /// AssetDatabase, so it returns at once there. Safe to skip: <see cref="Registry"/> still loads on demand.
        /// </summary>
        public static System.Collections.IEnumerator PreloadRegistry(Action<float>? progress = null)
        {
#if UNITY_EDITOR
            progress?.Invoke(1f);
            yield break;
#else
            if (_registry != null || _registryTried)
            {
                progress?.Invoke(1f);
                yield break;
            }

            var request = Resources.LoadAsync<PlayerAssetRegistry>(PlayerAssetRegistry.ResourcesName);
            while (!request.isDone)
            {
                progress?.Invoke(request.progress);
                yield return null;
            }

            if (!_registryTried)
            {
                _registryTried = true;
                _registry = request.asset as PlayerAssetRegistry;
                if (_registry == null)
                {
                    Debug.LogError("Survival player asset bake missing (Resources/" + PlayerAssetRegistry.ResourcesName +
                                   "). Run Survival/Player Build/Bake Player Assets in the Editor and rebuild.");
                }
            }

            progress?.Invoke(1f);
#endif
        }

        public static PlayerAssetRegistry? Registry()
        {
            if (_registry == null && !_registryTried)
            {
                _registryTried = true;
                _registry = Resources.Load<PlayerAssetRegistry>(PlayerAssetRegistry.ResourcesName);
#if !UNITY_EDITOR
                if (_registry == null)
                {
                    Debug.LogError("Survival player asset bake missing (Resources/" + PlayerAssetRegistry.ResourcesName +
                                   "). Run Survival/Player Build/Bake Player Assets in the Editor and rebuild.");
                }
#endif
            }

            return _registry;
        }

#if UNITY_EDITOR
        /// <summary>Editor: drop the cached registry after a bake.</summary>
        public static void ResetRegistry()
        {
            _registry = null;
            _registryTried = false;
        }

        private static void Note(string path, bool raw)
        {
            var handler = Requested;
            if (handler != null)
            {
                handler(Normalize(path), raw);
            }
        }
#endif

        private static string DecodeUtf8(byte[] bytes)
        {
            // File.ReadAllText drops a UTF-8 BOM; match it.
            var offset = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
            return Encoding.UTF8.GetString(bytes, offset, bytes.Length - offset);
        }

        private static void Miss(string path)
        {
            if (Missing.Add(path))
            {
                Debug.LogError("Not in the player asset bake: " + Normalize(path) +
                               ". Re-run Survival/Player Build/Bake Player Assets in the Editor and rebuild.");
            }
        }

        private static string SafeCwd()
        {
            try
            {
                return Directory.GetCurrentDirectory().Replace('\\', '/').TrimEnd('/');
            }
            catch (Exception)
            {
                return "";
            }
        }

        private static string Collapse(string p)
        {
            if (p.IndexOf("/./", StringComparison.Ordinal) < 0 && p.IndexOf("/../", StringComparison.Ordinal) < 0 && p.IndexOf("//", StringComparison.Ordinal) < 0)
            {
                return p;
            }

            var parts = new List<string>();
            foreach (var part in p.Split('/'))
            {
                if (part.Length == 0 || part == ".")
                {
                    continue;
                }

                if (part == ".." && parts.Count > 0)
                {
                    parts.RemoveAt(parts.Count - 1);
                    continue;
                }

                parts.Add(part);
            }

            return string.Join("/", parts);
        }
    }
}
