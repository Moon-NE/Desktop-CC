using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MintUnityFull
{
    internal sealed class CodexApproval
    {
        internal const string Command = "item/commandExecution/requestApproval";
        internal const string Files = "item/fileChange/requestApproval";
        internal const string Permissions = "item/permissions/requestApproval";
        internal readonly string Method;
        readonly JObject request;
        readonly JArray changes;
        internal readonly string TaskTitle;
        readonly string taskDirectory;

        internal CodexApproval(string method, JObject request, JArray changes, string taskTitle, string taskDirectory)
        {
            Method = method;
            this.request = request;
            this.changes = changes;
            TaskTitle = taskTitle;
            this.taskDirectory = taskDirectory;
        }

        internal CodexApproval WithChanges(JArray files) => new CodexApproval(Method, request, files, TaskTitle, taskDirectory);
        internal bool HasGrantRoot => !string.IsNullOrWhiteSpace((string)request["grantRoot"]);
        bool Offers(string decision) => !(request["availableDecisions"] is JArray choices)
            || choices.Any(choice => choice.Type == JTokenType.String && (string)choice == decision);
        internal bool RejectEndsTurn => Method == Command && !Offers("decline");
        internal bool RejectByInterrupt => RejectEndsTurn && !Offers("cancel");
        internal bool CanApprove
        {
            get
            {
                switch (Method)
                {
                    case Command:
                        return Offers("accept") && (!string.IsNullOrWhiteSpace((string)request["command"])
                            || !string.IsNullOrWhiteSpace((string)request["networkApprovalContext"]?["host"]));
                    case Files:
                        return changes?.Count > 0 && changes.All(f => !string.IsNullOrWhiteSpace((string)f["path"])
                            && f["kind"]?["type"]?.Type == JTokenType.String && f["diff"]?.Type == JTokenType.String);
                    case Permissions: return request["permissions"] is JObject profile && profile.Properties().Any(p => p.Value.HasValues);
                    default: return false;
                }
            }
        }

        internal JObject Response(bool allow)
        {
            if (allow && !CanApprove) return null;
            if (Method == Permissions)
                return new JObject { ["permissions"] = allow ? request["permissions"].DeepClone() : new JObject(), ["scope"] = "turn" };
            return new JObject { ["decision"] = allow ? "accept" : RejectEndsTurn ? "cancel" : "decline" };
        }

        internal string Describe(Func<string,string,string,string> t)
        {
            var parts = new List<string>();
            void Section(string heading, string value)
            {
                if (!string.IsNullOrWhiteSpace(value)) parts.Add(heading + "\n" + value);
            }
            if (Method == Command)
            {
                var stdin = (string)request["kind"] == "writeStdin";
                Section(stdin ? t("发往终端的输入","端末への入力","Terminal input") : t("执行命令","実行するコマンド","Command"),
                    (string)request["command"]);
                if (request["networkApprovalContext"] is JObject net)
                    Section(t("连接目标","接続先","Network destination"), (string)net["protocol"] + " · " + (string)net["host"]);
            }
            if (Method == Files && changes != null)
            {
                foreach (var f in changes)
                {
                    var kind = f["kind"];
                    string action = (string)kind?["type"];
                    if (action == "add") action = t("新建文件","ファイル作成","Create file");
                    else if (action == "delete") action = t("删除文件","ファイル削除","Delete file");
                    else if (action == "update") action = t("修改文件","ファイル変更","Edit file");
                    var move = (string)(kind?["move_path"] ?? kind?["movePath"]);
                    Section(action ?? t("文件改动","ファイル変更","File change"),
                        (string)f["path"] + (move == null ? "" : " → " + move) + "\n" + (string)f["diff"]);
                }
            }
            if (HasGrantRoot) Section(t("请求本次会话内可写的目录","この会話で書き込みを求める範囲","Requested write root for this session"), (string)request["grantRoot"]);
            if (request["cwd"]?.Type == JTokenType.String) Section(t("工作目录","作業フォルダー","Working directory"), (string)request["cwd"]);
            else Section(t("任务目录","タスクのフォルダー","Task folder"), taskDirectory);
            Section(t("执行环境","実行環境","Environment"), (string)request["environmentId"]);
            if ((request["permissions"] as JObject ?? request["additionalPermissions"] as JObject) is JObject permissions)
            {
                foreach (var p in permissions.Properties().Where(p => p.Value.Type != JTokenType.Null))
                {
                    if (p.Name == "network" && p.Value["enabled"]?.Type == JTokenType.Boolean && p.Value.Count() == 1)
                        Section(t("网络访问","ネットワークアクセス","Network access"), (bool)p.Value["enabled"] ? t("启用","有効","Enable") : t("禁用","無効","Disable"));
                    else if (p.Name == "fileSystem" && p.Value is JObject fs)
                    {
                        foreach (var entry in fs.Properties().Where(x => x.Value.Type != JTokenType.Null))
                        {
                            if (entry.Name == "entries" && entry.Value is JArray entries)
                            {
                                foreach (var rule in entries)
                                {
                                    var target = rule["path"];
                                    var access = (string)rule["access"];
                                    string label = access == "read" ? t("允许读取","読み取り","Read access")
                                        : access == "write" ? t("允许写入","書き込み","Write access")
                                        : access == "deny" ? t("禁止访问","アクセス禁止","Deny access") : access;
                                    string location = (string)(target?["path"] ?? target?["pattern"]) ?? target?.ToString(Formatting.None);
                                    Section(label ?? entry.Name, location ?? rule.ToString(Formatting.None));
                                }
                                continue;
                            }
                            string title = entry.Name == "read" ? t("允许读取","読み取り","Read access")
                                : entry.Name == "write" ? t("允许写入","書き込み","Write access") : entry.Name;
                            string value = entry.Value is JArray paths && paths.All(v => v.Type == JTokenType.String)
                                ? string.Join("\n",paths.Values<string>()) : entry.Value.ToString(Formatting.Indented);
                            Section(title, value);
                        }
                    }
                    else Section(p.Name, p.Value.ToString(Formatting.Indented));
                }
            }
            Section(t("申请理由","申請理由","Reason"), (string)request["reason"]);
            if (!CanApprove)
                parts.Insert(0,t("当前请求缺少可核对的操作，或未提供单次允许选项。","操作の詳細または一度だけ許可する選択肢がありません。","The operation details or a one-time approval option are unavailable."));
            return string.Join("\n\n",parts);
        }
    }
}
