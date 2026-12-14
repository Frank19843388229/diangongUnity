using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SafetyAI
{
    /// <summary>知识库条目:标题 + 关键词 + 标准答案内容。</summary>
    [Serializable]
    public class KnowledgeEntry
    {
        public string title;
        public string[] keywords;
        public string content;
    }

    /// <summary>JSON 根对象(JsonUtility 不支持顶层数组,故包一层)。</summary>
    [Serializable]
    public class KnowledgeEntryList
    {
        public List<KnowledgeEntry> entries = new List<KnowledgeEntry>();
    }

    /// <summary>
    /// 安全知识库:从 Resources/AI/safety_knowledge.json 加载条目,
    /// 按关键词命中数检索最相关的条目,供本地大模型回答时引用(检索增强)。
    /// 扩充知识:直接编辑该 JSON 文件,无需改代码。
    /// </summary>
    public static class SafetyKnowledgeBase
    {
        public const string DefaultResourcePath = "AI/safety_knowledge";

        static KnowledgeEntryList cache;
        static string cachePath;
        static bool loaded;

        public static KnowledgeEntryList Entries => Get(DefaultResourcePath);

        /// <summary>按资源路径取知识库(不含扩展名)。路径为空时用默认通用知识库。</summary>
        public static KnowledgeEntryList Get(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) resourcePath = DefaultResourcePath;
            if (!loaded || cachePath != resourcePath) Load(resourcePath);
            return cache;
        }

        public static void Load()
        {
            Load(DefaultResourcePath);
        }

        public static void Load(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) resourcePath = DefaultResourcePath;
            loaded = true;
            cachePath = resourcePath;
            cache = new KnowledgeEntryList();
            var asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null)
            {
                Debug.LogWarning($"[知识库] 未找到 {resourcePath}.json");
                return;
            }
            try
            {
                cache = JsonUtility.FromJson<KnowledgeEntryList>(asset.text);
                Debug.Log($"[知识库] 已加载 {cache.entries.Count} 条知识（{resourcePath}）");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[知识库] JSON 解析失败: {ex.Message}");
                cache = new KnowledgeEntryList();
            }
        }

        /// <summary>强制重新加载(外部改了 JSON 后调用)。</summary>
        public static void Reload()
        {
            Load(cachePath ?? DefaultResourcePath);
        }

        /// <summary>按关键词命中数检索,返回得分最高的条目(降序)。score=0 的条目不返回。</summary>
        public static List<(KnowledgeEntry entry, int score)> Search(string question, int maxResults = 2, string resourcePath = null)
        {
            var result = new List<(KnowledgeEntry entry, int score)>();
            if (string.IsNullOrWhiteSpace(question)) return result;
            var entries = Get(resourcePath)?.entries;
            if (entries == null) return result;

            foreach (var e in entries)
            {
                if (e?.keywords == null) continue;
                int score = 0;
                foreach (var kw in e.keywords)
                {
                    if (string.IsNullOrEmpty(kw)) continue;
                    if (question.Contains(kw)) score += kw.Length; // 越长的关键词命中权重越高
                }
                // 标题命中也计分
                if (!string.IsNullOrEmpty(e.title) && question.Contains(e.title)) score += e.title.Length;
                if (score > 0) result.Add((e, score));
            }

            return result.OrderByDescending(x => x.score).Take(maxResults).ToList();
        }

        /// <summary>检索命中的条目标题(用于在回答里展示依据)。</summary>
        public static string SearchBasisTitles(string question, int maxResults = 2, string resourcePath = null)
        {
            var hits = Search(question, maxResults, resourcePath);
            return hits.Count > 0 ? string.Join("、", hits.Select(h => h.entry.title)) : null;
        }

        /// <summary>把命中的条目拼成参考资料文本(喂给本地模型)。</summary>
        public static string SearchAsReference(string question, int maxResults = 2, string resourcePath = null)
        {
            var hits = Search(question, maxResults, resourcePath);
            if (hits.Count == 0) return null;
            var lines = hits.Select(h => $"【{h.entry.title}】{h.entry.content}");
            return string.Join("\n", lines);
        }
    }
}
