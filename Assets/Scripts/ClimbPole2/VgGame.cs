using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace ClimbPole2
{
    /// <summary>
    /// 视频互动版登杆作业：真人实操视频播到关键步骤自动暂停，弹 galgame 式对话框与选项，
    /// 选对继续播放正确示范，选错扣分并讲解原因。
    /// </summary>
    public class VgGame : MonoBehaviour
    {
        public const string LevelScene = "ClimbPole2";
        public const string LevelSelectScene = "LevelSelect";

        enum State { Loading, Playing, Asking, Explaining, Resuming, Finished }

        VideoPlayer player;
        RenderTexture target;
        AudioSource audio;
        VgHud hud;
        VgNode[] nodes;
        State state = State.Loading;
        int clipIndex = -1;

        int index;
        int score = 100;
        float time;
        bool running;
        bool finished;
        readonly List<string> notes = new List<string>();

        // 答错时让本地 AI 点评一句；模型没就绪/失败就用预设吐槽兜底
        LocalChat scoldChat;
        int scoldSeq;
        static readonly string[] ScoldFallbacks =
        {
            "这都选错，真上杆可没人替你兜底。",
            "规程白学了？回去把这一条抄三遍。",
            "眼睛往哪儿看？安全这事可不开玩笑。",
            "错得这么干脆，工器具可不会惯着你。",
            "再错一次，今天的杆就别上了。",
        };

        public void Init(Camera cam)
        {
            nodes = VgDefs.Nodes();

            hud = VgHud.Create(transform);
            hud.onBack = Back;
            hud.onReplaySegment = ReplaySegment;
            hud.SetScore(score);
            hud.SetTime(0f);
            hud.SetNode(0, nodes.Length, nodes[0]);

            UiKit.EnsureEventSystem();
            BuildPlayer();

            running = true;
            EnterNode(0);
        }

        void BuildPlayer()
        {
            var go = new GameObject("VideoPlayer");
            go.transform.SetParent(transform, false);

            target = new RenderTexture(648, 1180, 0);
            target.name = "VgVideoRT";
            hud.SetVideo(target);

            audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false;

            player = go.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.waitForFirstFrame = true;
            player.isLooping = false;
            player.skipOnDrop = true;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = target;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.SetTargetAudioSource(0, audio);
            player.source = VideoSource.VideoClip;
            player.prepareCompleted += OnPrepared;
            player.errorReceived += OnError;
        }

        void OnPrepared(VideoPlayer p) { }

        void OnError(VideoPlayer p, string message)
        {
            Debug.LogWarning("[VgGame] 视频错误: " + message);
            hud.SetExplain("视频播放出错：" + message, GameDefs.Bad);
        }

        void Update()
        {
            if (running && !finished)
            {
                time += Time.deltaTime;
                hud.SetTime(time);
            }
            if (player == null || !player.isPlaying) return;

            var node = nodes[index];
            float now = (float)player.time;

            if (state == State.Playing && now >= node.AskAt)
            {
                player.Pause();
                BeginAsk();
            }
            else if (state == State.Resuming && now >= node.End)
            {
                if (index + 1 >= nodes.Length) Finish();
                else EnterNode(index + 1);
            }
        }

        // ------------------------------------------------------------ 节点
        void EnterNode(int i)
        {
            index = i;
            var node = nodes[i];
            state = State.Loading;
            hud.SetNode(i, nodes.Length, node);
            hud.ClearOptions();
            hud.HideContinue();
            hud.HideAnswerCover();
            hud.SetExplain("", GameDefs.Muted);
            hud.Say(node.Speaker, node.Line);
            hud.SetHeader(VgDefs.ClipTitles[node.Clip], VgDefs.ClipSubs[node.Clip]);

            if (node.Clip != clipIndex) StartCoroutine(SwitchClip(node));
            else PlayFrom(node);
        }

        /// <summary>切到节点所属的那段视频（media5 科目一 → media3 登杆）。</summary>
        IEnumerator SwitchClip(VgNode node)
        {
            hud.SetPlaying(false);
            hud.SetExplain("正在加载视频…", GameDefs.Muted);

            var clip = Resources.Load<VideoClip>(VgDefs.Clips[node.Clip]);
            if (clip == null)
            {
                hud.SetExplain("未找到视频 Assets/Resources/" + VgDefs.Clips[node.Clip] + ".mp4", GameDefs.Bad);
                yield break;
            }

            clipIndex = node.Clip;
            player.Stop();
            player.clip = clip;
            player.Prepare();

            float t = 0f;
            while (!player.isPrepared && t < 25f)
            {
                t += Time.deltaTime;
                yield return null;
            }
            if (!player.isPrepared)
            {
                hud.SetExplain("视频加载超时，请确认 Assets/Resources/" + VgDefs.Clips[node.Clip] + ".mp4 已导入。", GameDefs.Bad);
                yield break;
            }

            hud.SetExplain("", GameDefs.Muted);
            hud.SetHeader(VgDefs.ClipTitles[node.Clip], VgDefs.ClipSubs[node.Clip]);
            hud.SetVideoAspect(player.height > 0 ? (float)player.width / player.height : 0f);
            PlayFrom(node);
        }

        void PlayFrom(VgNode node)
        {
            state = State.Playing;
            hud.SetPlaying(true);
            float start = Mathf.Max(node.Start, VgDefs.IntroSkip[node.Clip]);
            if (Mathf.Abs((float)player.time - start) > 0.25f) player.time = start;
            player.Play();
        }

        void BeginAsk()
        {
            state = State.Asking;
            hud.SetPlaying(false);
            hud.ShowAnswerCover();
            var node = nodes[index];
            hud.SetExplain("▶ " + node.Question, GameDefs.Accent);
            hud.ShowOptions(node.Options, OnPick);
            hud.HideContinue();
        }

        void OnPick(int pick)
        {
            if (state != State.Asking) return;
            var node = nodes[index];

            if (pick == node.Answer)
            {
                hud.MarkOption(pick, true);
                state = State.Explaining;
                hud.SetExplain("✔ " + node.Explain, GameDefs.Good);
                hud.ShowContinue("看示范 ▶", ResumeAfterAnswer);
            }
            else
            {
                hud.MarkOption(pick, false);
                string why = node.Note;
                if (node.Wrong != null && pick < node.Wrong.Length && !string.IsNullOrEmpty(node.Wrong[pick]))
                    why = node.Wrong[pick];
                Penalty(node.Penalty, why);
                hud.SetExplain("✘ " + why + "。请重新选择。", GameDefs.Bad);
                ScoldPlayer(node, why);
            }
        }

        /// <summary>答错后让本地 AI 用一句话批评考生；模型未就绪时直接用预设吐槽。</summary>
        async void ScoldPlayer(VgNode node, string why)
        {
            int seq = ++scoldSeq;
            if (scoldChat == null) scoldChat = FindAnyObjectByType<LocalChat>();
            if (scoldChat == null || !scoldChat.IsReady)
            {
                ShowScold(seq, why, ScoldFallbacks[UnityEngine.Random.Range(0, ScoldFallbacks.Length)]);
                return;
            }

            string prompt = "考生在登杆安全题上答错了。题目：" + node.Question +
                            " 正确答案：" + node.Options[node.Answer] +
                            "。请用一句不超过20字的口语批评他，语气严厉但不侮辱，只输出这句话。";
            int historyBefore = scoldChat.HistoryCount;
            string reply = null;
            try { reply = await scoldChat.Ask(prompt); }
            catch (System.Exception ex) { Debug.LogWarning("[AI点评] 调用失败：" + ex.Message); }
            scoldChat.TrimHistory(historyBefore);

            reply = CleanScold(reply);
            if (string.IsNullOrEmpty(reply) || SafetyQARig.IsRepeating(reply))
                reply = ScoldFallbacks[UnityEngine.Random.Range(0, ScoldFallbacks.Length)];
            ShowScold(seq, why, reply);
        }

        void ShowScold(int seq, string why, string scold)
        {
            // 已经答对/换题就让旧点评作废
            if (seq != scoldSeq || state != State.Asking) return;
            hud.SetExplain("✘ " + why + "。请重新选择。\n" +
                           "<color=#F2C94C>AI 点评：" + Escape(scold) + "</color>", GameDefs.Bad);
        }

        static string CleanScold(string s)
        {
            if (string.IsNullOrEmpty(s)) return null;
            s = s.Replace("\r", " ").Replace("\n", " ").Replace("\"", "").Replace("“", "").Replace("”", "").Trim();
            if (s.Length > 40) s = s.Substring(0, 40);
            return s;
        }

        static string Escape(string s) => string.IsNullOrEmpty(s) ? s : s.Replace("<", "＜").Replace(">", "＞");

        /// <summary>答对后继续播放本节点的正确示范，播到 End 再进下一节点。</summary>
        void ResumeAfterAnswer()
        {
            if (state != State.Explaining) return;
            state = State.Resuming;
            hud.ClearOptions();
            hud.HideContinue();
            hud.HideAnswerCover();
            hud.SetExplain("", GameDefs.Muted);
            hud.SetPlaying(true);
            player.Play();
        }

        void ReplaySegment()
        {
            if (finished || player == null || !player.isPrepared) return;
            hud.HideAnswerCover();
            if (state == State.Asking || state == State.Explaining || state == State.Resuming)
            {
                var node = nodes[index];
                hud.ClearOptions();
                hud.HideContinue();
                hud.SetExplain("", GameDefs.Muted);
                state = State.Playing;
                hud.SetPlaying(true);
                player.time = Mathf.Max(node.Start, VgDefs.IntroSkip[node.Clip]);
                player.Play();
            }
            else if (state == State.Playing)
            {
                var node = nodes[index];
                player.time = Mathf.Max(node.Start, VgDefs.IntroSkip[node.Clip]);
                player.Play();
            }
        }

        // ------------------------------------------------------------ helpers
        void Penalty(int value, string note)
        {
            score = Mathf.Max(0, score - value);
            hud.SetScore(score);
            if (!notes.Contains(note)) notes.Add(note);
        }

        void Finish()
        {
            finished = true;
            running = false;
            state = State.Finished;
            hud.SetPlaying(false);
            hud.HideAnswerCover();
            if (player != null && player.isPlaying) player.Pause();

            score = Mathf.Max(0, score);
            hud.SetScore(score);
            int stars = score >= 95 ? 3 : score >= 80 ? 2 : 1;
            var list = new List<string>();
            if (notes.Count == 0) list.Add("全程按规程操作，回答全部正确，未出现扣分项。");
            else
            {
                list.Add("扣分项：");
                list.AddRange(notes);
            }
            list.Add("用时 " + Mathf.FloorToInt(time / 60f).ToString("00") + ":" + Mathf.FloorToInt(time % 60f).ToString("00"));
            hud.ShowResult(score, stars, list, Replay, Back);
        }

        void Replay()
        {
            SceneManager.LoadScene(LevelScene);
        }

        void Back()
        {
            SceneManager.LoadScene(LevelSelectScene);
        }

        void OnDestroy()
        {
            if (player != null)
            {
                player.prepareCompleted -= OnPrepared;
                player.errorReceived -= OnError;
            }
            if (target != null)
            {
                target.Release();
                Destroy(target);
            }
        }
    }
}
