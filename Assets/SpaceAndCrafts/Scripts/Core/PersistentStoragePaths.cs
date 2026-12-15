using System;
using System.IO;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SpaceAndCrafts.Core
{
    /// <summary>
    /// Resolves persistent save paths. Editor acceptance runs can use a session-only
    /// isolated root; player builds always use Application.persistentDataPath.
    /// </summary>
    public static class PersistentStoragePaths
    {
#if UNITY_EDITOR
        private const string ActiveSessionKey = "SpaceAndCrafts.IsolatedSaveSession.Active";
        private const string RootPathKey = "SpaceAndCrafts.IsolatedSaveSession.Root";
#endif

        public static string RootPath
        {
            get
            {
#if UNITY_EDITOR
                if (SessionState.GetBool(ActiveSessionKey, false))
                {
                    var isolatedRoot = SessionState.GetString(RootPathKey, string.Empty);
                    if (string.IsNullOrWhiteSpace(isolatedRoot))
                    {
                        throw new InvalidOperationException(
                            "An isolated save session is active, but its root was cleared. Refusing to fall back to user data.");
                    }

                    var fullRoot = Path.GetFullPath(isolatedRoot);
                    if (!IsWithinAcceptanceTemp(fullRoot))
                    {
                        throw new InvalidOperationException(
                            $"Isolated save root must stay under the project Temp/ArrivalFreshSaveAcceptance folder: {fullRoot}");
                    }

                    return fullRoot;
                }
#endif
                return Application.persistentDataPath;
            }
        }

        public static bool IsWithinRoot(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            var fullPath = Path.GetFullPath(path);
            var root = NormalizeDirectoryPath(RootPath);
            return string.Equals(fullPath, root, StringComparison.OrdinalIgnoreCase)
                || fullPath.StartsWith(WithTrailingSeparator(root), StringComparison.OrdinalIgnoreCase);
        }

#if UNITY_EDITOR
        public static bool IsEditorIsolatedSessionActive => SessionState.GetBool(ActiveSessionKey, false);

        public static void BeginEditorIsolatedSession(string rootPath)
        {
            if (string.IsNullOrWhiteSpace(rootPath))
            {
                throw new ArgumentException("An isolated test save root is required.", nameof(rootPath));
            }

            var fullRoot = Path.GetFullPath(rootPath);
            if (!IsWithinAcceptanceTemp(fullRoot))
            {
                throw new ArgumentException(
                    $"The isolated save root must be under the project Temp/ArrivalFreshSaveAcceptance folder: {fullRoot}",
                    nameof(rootPath));
            }

            Directory.CreateDirectory(fullRoot);
            SessionState.SetString(RootPathKey, fullRoot);
            SessionState.SetBool(ActiveSessionKey, true);
        }

        /// <summary>
        /// Clears only the root while retaining the active sentinel. This makes
        /// accidental save calls fail closed during an unexpected reload/cancel.
        /// </summary>
        public static void DisableEditorIsolatedRoot()
        {
            if (SessionState.GetBool(ActiveSessionKey, false))
            {
                SessionState.EraseString(RootPathKey);
            }
        }

        public static void EndEditorIsolatedSession()
        {
            SessionState.EraseString(RootPathKey);
            SessionState.SetBool(ActiveSessionKey, false);
        }

        private static bool IsWithinAcceptanceTemp(string fullPath)
        {
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var tempRoot = Path.Combine(projectRoot, "Temp");
            var acceptanceRootPath = Path.Combine(tempRoot, "ArrivalFreshSaveAcceptance");

            // Check before Directory.CreateDirectory and on every root resolution.
            // A junction or symlink could otherwise redirect isolated test writes
            // outside the project Temp tree.
            RejectReparsePointIfPresent(tempRoot);
            RejectReparsePointIfPresent(acceptanceRootPath);

            var acceptanceRoot = NormalizeDirectoryPath(
                acceptanceRootPath);
            return fullPath.StartsWith(WithTrailingSeparator(acceptanceRoot),
                StringComparison.OrdinalIgnoreCase);
        }

        private static void RejectReparsePointIfPresent(string directoryPath)
        {
            if (!Directory.Exists(directoryPath))
            {
                if (File.Exists(directoryPath))
                {
                    throw new IOException($"Expected an isolated-save directory but found a file: {directoryPath}");
                }

                return;
            }

            var attributes = File.GetAttributes(directoryPath);
            if ((attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new IOException($"Refusing isolated-save path through a reparse point: {directoryPath}");
            }
        }
#endif

        private static string NormalizeDirectoryPath(string path)
        {
            var fullPath = Path.GetFullPath(path);
            var filesystemRoot = Path.GetPathRoot(fullPath) ?? string.Empty;
            while (fullPath.Length > filesystemRoot.Length
                && (fullPath[fullPath.Length - 1] == Path.DirectorySeparatorChar
                    || fullPath[fullPath.Length - 1] == Path.AltDirectorySeparatorChar))
            {
                fullPath = fullPath.Substring(0, fullPath.Length - 1);
            }

            return fullPath;
        }

        private static string WithTrailingSeparator(string path)
        {
            if (path.Length > 0
                && (path[path.Length - 1] == Path.DirectorySeparatorChar
                    || path[path.Length - 1] == Path.AltDirectorySeparatorChar))
            {
                return path;
            }

            return path + Path.DirectorySeparatorChar;
        }
    }
}
