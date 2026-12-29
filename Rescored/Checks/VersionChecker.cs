using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace Rescored.Checks
{
    [Serializable]
    public class VersionData
    {
        public string URL;
        public string DOWNLOAD;
        public VersionPart VERSION;
    }

    [Serializable]
    public struct VersionPart
    {
        public int MAJOR;
        public int MINOR;
        public int PATCH;
        public int BUILD;
    }

    [KSPAddon(KSPAddon.Startup.Instantly, true)]
    public class VersionChecker : MonoBehaviour
    {
        public static Version installedVersion;
        public static Version latestVersion;
        public static bool outdated;

        protected void Start()
        {
            DontDestroyOnLoad(this);

            var currentData = ReadVersionFile();

            if (currentData != null)
                StartCoroutine(CheckVersion(currentData));
        }

        private VersionData ReadVersionFile()
        {
            var versionPath = Path.Combine(KSPUtil.ApplicationRootPath, "GameData", Meta.name, Meta.name + ".version");

            if (!File.Exists(versionPath))
            {
                Debug.Log("[Rescored.VersionChecker] Version file not found: " + versionPath);
                return null;
            }

            try
            {
                string json = File.ReadAllText(versionPath);
                return ParseVersionData(json);
            }
            catch (Exception e)
            {
                Debug.Log("[Rescored.VersionChecker] Failed to parse local version: " + e);
                return null;
            }
        }

        private VersionData ParseVersionData(string json)
        {
            Dictionary<string, object> root = Json.Deserialize(json) as Dictionary<string, object>;

            if (root == null)
                return null;

            return new VersionData
            {
                URL = root.ContainsKey("URL") ? (string)root["URL"] : null,
                DOWNLOAD = root.ContainsKey("DOWNLOAD") ? (string)root["DOWNLOAD"] : null,
                VERSION = ParseVersionPart(root, "VERSION"),
            };
        }

        private VersionPart ParseVersionPart(Dictionary<string, object> root, string key)
        {
            if (!root.ContainsKey(key))
                return default;

            // Newer version files use a string instead of an object.
            if (root[key] is string versionString)
                return ParseVersionString(versionString);

            if (!(root[key] is Dictionary<string, object> dict))
                return default;

            return new VersionPart
            {
                MAJOR = dict.ContainsKey("MAJOR") ? (int)(long)dict["MAJOR"] : 0,
                MINOR = dict.ContainsKey("MINOR") ? (int)(long)dict["MINOR"] : 0,
                PATCH = dict.ContainsKey("PATCH") ? (int)(long)dict["PATCH"] : 0,
                BUILD = dict.ContainsKey("BUILD") ? (int)(long)dict["BUILD"] : 0,
            };
        }

        private VersionPart ParseVersionString(string versionString)
        {
            var parts = versionString.Split('.');

            int Part(int index) => parts.Length > index && int.TryParse(parts[index], out int value) ? value : 0;

            return new VersionPart
            {
                MAJOR = Part(0),
                MINOR = Part(1),
                PATCH = Part(2),
                BUILD = Part(3),
            };
        }

        /// <summary>
        /// Compare the current version to the latest version via web request and show a pop up.
        /// </summary>
        /// <param name="currentData"></param>
        /// <returns></returns>
        private IEnumerator CheckVersion(VersionData currentData)
        {
            using (var request = UnityWebRequest.Get(currentData.URL))
            {
                yield return request.SendWebRequest();

                if (request.isNetworkError || request.isHttpError)
                {
                    Debug.Log("[Rescored.VersionChecker] Failed to fetch version: " + request.error);
                    yield break;
                }

                var json = request.downloadHandler.text;

                VersionData remoteData = ParseVersionData(json);
                if (remoteData == null)
                {
                    Debug.Log("[Rescored.VersionChecker] Failed to parse remote version.");
                    yield break;
                }

                var cur = currentData.VERSION;
                var rem = remoteData.VERSION;

                installedVersion = new Version(cur.MAJOR, cur.MINOR, cur.PATCH, cur.BUILD);
                latestVersion = new Version(rem.MAJOR, rem.MINOR, rem.PATCH, rem.BUILD);

                Debug.Log($"[Rescored.VersionChecker] Installed: {installedVersion} | Latest: {latestVersion}");

                outdated = installedVersion.CompareTo(latestVersion) < 0;
                if (outdated)
                    ShowPopup(installedVersion, latestVersion);
            }
        }

        private void ShowPopup(Version local, Version remote)
        {
            PopupDialog.SpawnPopupDialog(
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new MultiOptionDialog(
                    "VersionCheckPopup",
                    $"A newer version of {Meta.name} is available.\nPlease update at your earliest convenience.\n\nInstalled: {local}\nLatest: {remote}",
                    "Update Available",
                    HighLogic.UISkin,
                    new DialogGUIButton("OK", () => { })
                    // todo: add link to patreon or github, wherever download lives
                ),
                false,
                HighLogic.UISkin
            );
        }

        protected void OnGUI()
        {
            if (!outdated)
                return;

            // todo: after public release, hide this with an #if DEBUG

            string message = $"Rescored is out of date. Installed: {installedVersion} | Latest: {latestVersion}";
            float padding = 10f;
            float width = 400f;
            float height = 25f;
            Rect rect = new Rect(Screen.width - width - padding, padding, width, height);
            GUI.Label(rect, message, HighLogic.Skin.label);
        }
    }
}