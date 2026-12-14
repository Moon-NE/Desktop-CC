using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MintUnityFull
{
    internal sealed partial class CodexDesk
    {
        internal sealed class Project
        {
            internal string Id, Name;
            internal string[] Roots;
        }

        readonly Dictionary<string, string> assignments = new Dictionary<string, string>();
        readonly Dictionary<string, Project> resolvedProjects = new Dictionary<string, Project>();
        readonly string projectLinksFile;
        bool linksUnreadable, linksWriteFailed;
        readonly Dictionary<string,string> pendingProjectLinks = new Dictionary<string,string>();
        readonly HashSet<string> linkingProjects = new HashSet<string>();
        internal List<Project> Projects { get; } = new List<Project>();
        internal Project CurrentProject { get; private set; }
        internal Project DraftProject { get; private set; }
        internal bool SavingProject { get; private set; }
        internal string ProjectWarning { get; private set; }
        internal bool ProjectLoading { get; private set; }
        internal static string CodexHome => Environment.GetEnvironmentVariable("CODEX_HOME") ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");

        internal void LoadProjects()
        {
            if (!Connected || ProjectLoading || SavingProject) return;
            ProjectLoading = true;
            ProjectWarning = null;
            var projects = new List<Project>();
            var cursors = new HashSet<string>();
            Action<string> page = null;
            page = cursor =>
            {
                var args = new JObject { ["limit"] = 100 };
                if (cursor != null) args["cursor"] = cursor;
                connection.Request("project/list", args, (result, error) =>
                {
                    if (error == null)
                    {
                        foreach (var row in result["data"]?.OfType<JObject>() ?? Enumerable.Empty<JObject>())
                        {
                            var project = ReadProject(row);
                            if (project != null) projects.Add(project);
                        }
                        var next = (string)result["nextCursor"];
                        if (!string.IsNullOrEmpty(next) && cursors.Add(next)) { page(next); return; }
                    }
                    if (error != null && Projects.Count > 0)
                    {
                        ProjectWarning = error;
                        ProjectLoading = false;
                        return;
                    }
                    ReadDesktopMembership(projects);
                    resolvedProjects.Clear();
                    if (error != null && projects.Count == 0) ProjectWarning = error.Split('\n')[0];
                    string previous = CurrentProject?.Id;
                    Projects.Clear();
                    Projects.AddRange(projects);
                    CurrentProject = Projects.Find(p => p.Id == previous);
                    if (DraftProject != null) DraftProject = Projects.Find(p => p.Id == DraftProject.Id) ?? DraftProject;
                    ProjectLoading = false;
                });
            };
            page(null);
        }

        static Project ReadProject(JObject row)
        {
            var id = (string)row?["id"];
            if (string.IsNullOrEmpty(id)) return null;
            return new Project { Id = id, Name = (string)row["name"] ?? id,
                Roots = (row["roots"] as JArray ?? new JArray()).Select(root => (string)root["path"]).Where(p => !string.IsNullOrEmpty(p)).ToArray() };
        }

        internal void UpdateProject(Project original, string name, string[] roots, Action<string> done)
        {
            if (!Connected || ProjectLoading || SavingProject) { done("@unavailable"); return; }
            var update = new JObject { ["projectId"] = original.Id };
            if (name != original.Name) update["name"] = name;
            if (!roots.SequenceEqual(original.Roots)) update["roots"] = new JArray(roots.Select(path => new JObject { ["path"] = path }));
            if (update.Count == 1) { done(null); return; }
            SavingProject = true;
            connection.Request("project/update", update, (result, error) =>
            {
                SavingProject = false;
                var saved = ReadProject(result?["project"] as JObject);
                if (error != null || saved?.Id != original.Id) { done(error ?? "@unconfirmed"); return; }
                int index = Projects.FindIndex(p => p.Id == saved.Id);
                if (index >= 0) Projects[index] = saved;
                else Projects.Add(saved);
                if (CurrentProject?.Id == saved.Id) CurrentProject = saved;
                if (DraftProject?.Id == saved.Id)
                {
                    if (Selected == null && Directory == (DraftProject.Roots.FirstOrDefault() ?? defaultDirectory))
                        Directory = saved.Roots.FirstOrDefault() ?? defaultDirectory;
                    DraftProject = saved;
                }
                resolvedProjects.Clear();
                done(null);
            });
        }

        void ReadDesktopMembership(List<Project> projects)
        {
            try
            {
                var file = Path.Combine(CodexHome, ".codex-global-state.json");
                if (!File.Exists(file)) return;
                var stateData = JObject.Parse(File.ReadAllText(file));
                var map = stateData["app-server-project-id-by-legacy-project-id-by-host"]?["local:" + CodexHome];
                var locals = stateData["local-projects"] as JObject;
                var membership = new Dictionary<string, string>();
                foreach (var entry in (stateData["thread-project-assignments"] as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
                {
                    var id = (string)entry.Value["projectId"];
                    if (id != null && (string)entry.Value["projectKind"] == "local")
                        membership[entry.Name] = (string)map?[id] ?? id;
                }
                foreach (var id in stateData["projectless-thread-ids"]?.Values<string>() ?? Enumerable.Empty<string>())
                    if (id != null && !membership.ContainsKey(id)) membership[id] = "";
                foreach (var entry in locals?.Properties() ?? Enumerable.Empty<JProperty>())
                {
                    string id = (string)map?[entry.Name] ?? entry.Name;
                    if (projects.Any(p => p.Id == id)) continue;
                    projects.Add(new Project { Id = id, Name = (string)entry.Value["name"] ?? id,
                        Roots = entry.Value["rootPaths"]?.Values<string>().Where(p => !string.IsNullOrEmpty(p)).ToArray() ?? new string[0] });
                }
                assignments.Clear();
                foreach (var pair in membership) assignments.Add(pair.Key, pair.Value);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException) { }
        }

        internal Project ProjectFor(Chat chat)
        {
            if (resolvedProjects.TryGetValue(chat.Id, out var found)) return found;
            var result = MatchProject(chat);
            resolvedProjects[chat.Id] = result;
            return result;
        }

        Project MatchProject(Chat chat)
        {
            if (!string.IsNullOrEmpty(chat.ProjectId))
                return Projects.Find(p => p.Id == chat.ProjectId);
            if (assignments.TryGetValue(chat.Id, out var id))
                return Projects.Find(p => p.Id == id);
            if (string.IsNullOrEmpty(chat.Directory)) return null;
            string cwd = chat.Directory.TrimEnd('\\', '/') + "\\";
            return Projects.SelectMany(p => p.Roots.Select(root => new { Project = p, Root = root.TrimEnd('\\','/') + "\\" }))
                .Where(p => cwd.StartsWith(p.Root, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.Root.Length).FirstOrDefault()?.Project;
        }

        internal void ChooseProject(Project project)
        {
            CurrentProject = project;
        }

        void ReadPendingProjectLinks()
        {
            try
            {
                if (!File.Exists(projectLinksFile)) return;
                foreach (var entry in JObject.Parse(File.ReadAllText(projectLinksFile)).Properties())
                {
                    if (!Guid.TryParse(entry.Name, out _) || entry.Value.Type != JTokenType.String)
                        throw new JsonSerializationException();
                    pendingProjectLinks[entry.Name] = (string)entry.Value;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                pendingProjectLinks.Clear();
                linksUnreadable = true;
                UnityEngine.Debug.LogWarning("Could not read pending Codex project assignments.");
            }
        }

        void SavePendingProjectLinks()
        {
            if (linksUnreadable || ephemeral) return;
            try
            {
                if (pendingProjectLinks.Count == 0) File.Delete(projectLinksFile);
                else AtomicFile.Json(projectLinksFile, pendingProjectLinks);
                linksWriteFailed = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                linksWriteFailed = true;
                UnityEngine.Debug.LogWarning("Could not save pending Codex project assignments.");
            }
        }

        void ReconcileProjectLink(Chat chat)
        {
            if (!pendingProjectLinks.TryGetValue(chat.Id, out string project)) return;
            if (!string.IsNullOrEmpty(chat.ProjectId))
            {
                // A later move in another client takes precedence over the original project.
                if (active != chat.Id || chat.ProjectId != project)
                {
                    pendingProjectLinks.Remove(chat.Id);
                    SavePendingProjectLinks();
                }
                return;
            }
            // Older standalone writers can acknowledge thread/start before the desktop catalog has a row.
            // Update only after observing this durable thread in the signed-in account's catalog.
            if (!linkingProjects.Add(chat.Id)) return;
            connection.Request("thread/metadata/update", new JObject { ["threadId"] = chat.Id, ["projectId"] = project }, (result, error) =>
            {
                linkingProjects.Remove(chat.Id);
                if (error != null) { CatalogError = error; return; }
                if ((string)result?["thread"]?["projectId"] == project)
                {
                    chat.ProjectId = project;
                    resolvedProjects.Remove(chat.Id);
                    nextScan = DateTime.MinValue;
                }
            });
        }
    }
}

