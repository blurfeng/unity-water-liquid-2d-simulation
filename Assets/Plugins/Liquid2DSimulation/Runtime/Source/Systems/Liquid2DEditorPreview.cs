#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
#endif

namespace Fs.Liquid2D
{
    /// <summary>
    /// 仿真用的时间。平时就是 <see cref="UnityEngine.Time"/> 的值；编辑模式里它不往前走，预览时由 Liquid2DEditorPreview 推进。
    /// The time the simulation goes by. Normally that of <see cref="UnityEngine.Time"/>, which doesn't advance in edit mode; there Liquid2DEditorPreview moves it on.
    /// シミュレーションが使う時間。通常は <see cref="UnityEngine.Time"/> の値。編集モードでは進まないため、プレビュー中は Liquid2DEditorPreview が進める。
    /// </summary>
    internal static class Liquid2DClock
    {
#if UNITY_EDITOR
        internal static double PreviewTime; // 秒。 // Seconds. // 秒。
        internal static float PreviewStep;  // 预览的物理步长（秒），0 = 没在预览。 // Physics step of the preview in seconds; 0 = no preview. // プレビューの物理ステップ（秒）、0 = プレビューなし。

        internal static float Time => PreviewStep > 0f ? (float)PreviewTime : UnityEngine.Time.time;
        internal static float FixedTime => PreviewStep > 0f ? (float)PreviewTime : UnityEngine.Time.fixedTime;
        internal static float FixedDeltaTime => PreviewStep > 0f ? PreviewStep : UnityEngine.Time.fixedDeltaTime;
#else
        internal static float Time => UnityEngine.Time.time;
        internal static float FixedTime => UnityEngine.Time.fixedTime;
        internal static float FixedDeltaTime => UnityEngine.Time.fixedDeltaTime;
#endif
    }

#if UNITY_EDITOR
    /// <summary>
    /// 不进 Play 就让流体动起来：在编辑模式里用打开的场景跑仿真，Scene 和 Game 视图里都看得到。只在编辑器里有，打包后没有这个类。先调 <see cref="Start"/>，再反复调 <see cref="Advance"/>，看完调 <see cref="Stop"/>。
    /// 启用着的喷射器、区域喷射器、初始粒子、碰撞器、力场和销毁区域都起作用，移动它们或改参数马上生效；只有区域、初始粒子和碰撞器用的 Mesh 是开始时读一次，改了要重来。刚体当成不动的；传感器、鼠标交互、Timeline 和你自己脚本里的 Start、Update 都不运行。自己写的碰撞器和力场也参加，但它们的 OnEnable 不会执行。
    /// 不改场景，停止后 Liquid2DSimulation 的静态设置也回到原来的值。进 Play、保存、打开或关闭场景、重新编译脚本、进 Prefab Mode、退出编辑器之前会自动停止。
    /// Runs the liquid without entering Play mode: the simulation works on the open scenes in edit mode, and shows in the Scene and Game views. Editor only; builds don't have this class. Call <see cref="Start"/>, then <see cref="Advance"/> over and over, and <see cref="Stop"/> when done.
    /// Enabled spawners, region spawners, initial particles, colliders, force fields and dead zones all take part, and moving them or changing their settings takes effect right away; only regions, initial particles and the Mesh of a collider are read once at the start, so start over after changing those. Rigidbodies count as fixed; sensors, the mouse interactor, Timeline and the Start and Update of your own scripts don't run. Your own colliders and force fields take part, too, but their OnEnable isn't called.
    /// The scene isn't changed, and stopping puts the static settings of Liquid2DSimulation back as they were. It stops by itself before Play mode, saving, opening or closing a scene, recompiling scripts, entering Prefab Mode and quitting the editor.
    /// Play モードに入らずに流体を動かす：編集モードで開いているシーンを使ってシミュレーションし、Scene ビューと Game ビューに表示する。エディター専用で、ビルドにこのクラスは含まれない。<see cref="Start"/> の後に <see cref="Advance"/> を繰り返し呼び、終わったら <see cref="Stop"/> を呼ぶ。
    /// 有効なスポナー、領域スポナー、初期粒子、コライダー、力場、破棄領域が働き、移動や設定の変更はすぐ反映される。領域、初期粒子、コライダーの Mesh だけは開始時に一度読むため、変更したらやり直すこと。剛体は動かないものとして扱い、センサー、マウス操作、Timeline、自作スクリプトの Start・Update は動かない。自作のコライダーや力場も参加するが、OnEnable は呼ばれない。
    /// シーンは変更されず、停止すると Liquid2DSimulation の静的設定も元に戻る。Play モードの開始、保存、シーンを開く・閉じる、スクリプトの再コンパイル、Prefab Mode に入る、エディターの終了の前に自動で停止する。
    /// </summary>
    public static class Liquid2DEditorPreview
    {
        private const float _maxCatchUp = 0.06f; // 一次最多补多少秒。 // The most seconds caught up at a time. // 一度に追いつく上限（秒）。
        private const double _maxWork = 0.05;    // 一次最多算多久（秒），免得编辑器卡住。 // The most time spent at a time, in seconds, so the editor stays responsive. // 一度に計算する時間の上限（秒）。エディターが固まらないように。

        // Liquid2DSimulation 的全部静态设置，用反射取，以后新增的也包括在内。 // All static settings of Liquid2DSimulation; found by reflection, so later additions are included. // Liquid2DSimulation の全静的設定。リフレクションで取得するため、今後の追加分も含まれる。
        private static readonly FieldInfo[] _settings = Array.FindAll(typeof(Liquid2DSimulation).GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic),
            f => !f.IsInitOnly && !f.IsLiteral && f.Name != "_instance");
        private static object[] _savedSettings;

        private static readonly HashSet<MonoBehaviour> _joined = new HashSet<MonoBehaviour>(); // 参加预览的组件。 // The components taking part. // 参加中のコンポーネント。
        private static readonly Action _repaintGameViews;
        private static double _nextScan; // 下次查看场景的时刻。 // When to look through the scene next. // 次にシーンを調べる時刻。
        private static double _lastSteps; // 上次走完步时编辑器的时间。 // Editor time when the last steps were done. // 前回ステップを終えたときのエディターの時刻。
        private static float _owed; // 已经过去、还没有走的秒数。 // Seconds that have passed but not been simulated yet. // 経過したがまだ進めていない秒数。

        static Liquid2DEditorPreview()
        {
            // 编辑模式里 Game 视图不会自己重画，Unity 也没有公开只刷新它的方法。找不到这个内部方法时刷新全部窗口，慢一些。 // In edit mode the Game view doesn't redraw by itself, and Unity has no public method to refresh just that. If this internal one is missing, all windows are refreshed, which is slower. // 編集モードの Game ビューは自動では再描画されず、それだけを更新する公開メソッドもない。この内部メソッドが見つからない場合は全ウィンドウを更新する（遅くなる）。
            var repaint = typeof(EditorWindow).Assembly.GetType("UnityEditor.PlayModeView")?.GetMethod("RepaintAll", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
            _repaintGameViews = (repaint == null ? null : (Action)Delegate.CreateDelegate(typeof(Action), repaint, false)) ?? UnityEditorInternal.InternalEditorUtility.RepaintAllViews;

            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
            EditorApplication.playModeStateChanged += _ => Stop();
            EditorSceneManager.sceneSaving += (_, _) => Stop();
            EditorSceneManager.sceneOpening += (_, _) => Stop();
            EditorSceneManager.sceneClosing += (_, _) => Stop();
            EditorSceneManager.newSceneCreated += (_, _, _) => Stop();
            PrefabStage.prefabStageOpened += _ => Stop();
        }

        /// <summary>正在预览（没有新的 <see cref="Advance"/> 时画面停住，但仍算在预览）。 // Whether a preview is running (without new calls to <see cref="Advance"/> the picture stands still, but it still counts). // プレビュー中か（<see cref="Advance"/> を呼ばない間は止まって見えるが、プレビュー中に含む）。</summary>
        public static bool IsRunning { get; private set; }

        /// <summary>
        /// 从头开始预览，正在预览就重来。Play 模式和 Prefab Mode 中不能预览，返回 false。
        /// Starts a preview from the beginning, or starts it over when one is running. Returns false in Play mode and Prefab Mode, where there is no preview.
        /// プレビューを最初から開始する。実行中ならやり直す。Play モードと Prefab Mode ではプレビューできず、false を返す。
        /// </summary>
        public static bool Start()
        {
            Stop();
            if (EditorApplication.isPlayingOrWillChangePlaymode || StageUtility.GetCurrentStage() != StageUtility.GetMainStage()) return false;

            _savedSettings = Array.ConvertAll(_settings, f => f.GetValue(null));
            Liquid2DSimulation.ResetStatics(); // 静态字段可能留着上次 Play 的值。 // Static fields may still hold the values of the last Play. // 静的フィールドに前回の Play の値が残っていることがある。
            IsRunning = true;
            _owed = 0f;
            _nextScan = Liquid2DClock.PreviewTime = 0.0;
            ApplyConfigs();
            // 编辑模式里，Unity 只对设了 runInEditMode 的组件调 Awake 和 OnDestroy，缓冲在那里申请和释放。 // In edit mode Unity calls Awake and OnDestroy, where the buffers are created and released, only on components with runInEditMode set. // 編集モードでは runInEditMode を設定したコンポーネントだけ Awake と OnDestroy が呼ばれ、バッファはそこで確保・解放される。
            new GameObject("[Liquid2DSimulation]") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Liquid2DSimulation>().runInEditMode = true;
            return true;
        }

        /// <summary>
        /// 让流体往前走 <paramref name="seconds"/> 秒，一般传上次调用以来经过的时间。不够一个物理步的留到下次；一次最多走 0.06 秒，跟不上时变成慢动作，不会越补越卡。要停住画面时接着调，传 0：等 GPU 的快照靠它收回来。没有在预览时什么都不做。自己写的碰撞器或力场在编辑模式里抛异常时，预览会停止并把异常打到 Console，所以之后要看 <see cref="IsRunning"/>。
        /// Moves the liquid on by <paramref name="seconds"/> seconds, usually the time since the last call. Less than a physics step is kept for the next call; at most 0.06 seconds are simulated at a time, so when the computer can't keep up the liquid runs in slow motion rather than bogging down the editor. To hold the picture still, keep calling it with 0: that is how snapshots waiting for the GPU come in. Does nothing when no preview is running. If a collider or force field of your own throws in edit mode, the preview stops and the exception goes to the Console, so check <see cref="IsRunning"/> afterwards.
        /// 流体を <paramref name="seconds"/> 秒進める（通常は前回の呼び出しからの経過時間）。1 物理ステップに満たない分は次回に持ち越す。一度に進めるのは最大 0.06 秒で、処理が追いつかない場合はエディターが重くなり続ける代わりにスローモーションになる。画面を止めておくときも 0 を渡して呼び続けること（GPU 待ちのスナップショットはこれで受け取る）。プレビュー中でなければ何もしない。自作のコライダーや力場が編集モードで例外を投げると、プレビューを停止して Console に出力するため、呼んだ後は <see cref="IsRunning"/> を確認すること。
        /// </summary>
        public static void Advance(float seconds)
        {
            if (!IsRunning) return;
            _owed = Mathf.Max(0f, Mathf.Min(_owed + seconds, Mathf.Max(_maxCatchUp, Liquid2DClock.PreviewStep)));
            bool due = _owed >= Liquid2DClock.PreviewStep;
            try
            {
                if (due) CatchUp();
                // 不走步也要调：等 GPU 的快照在这里收，回读的结果只保留一帧。放最后：会触发用户的回调。 // Called even without a step: it collects snapshots waiting for the GPU, and a readback lasts only one frame. Last: it runs user callbacks. // ステップがなくても呼ぶ：GPU 待ちのスナップショットをここで受け取り、読み戻しの結果は 1 フレームしか残らない。最後に呼ぶ（ユーザーのコールバックが動く）。
                Liquid2DSimulation.Instance.Update();
            }
            catch (Exception e) // 多半是用户自己的碰撞器、力场在编辑模式里跑不了，停下来，免得每帧报错。 // Most likely a custom collider or force field that can't work in edit mode; stop rather than report it every frame. // 多くは編集モードで動かない自作のコライダーや力場。毎フレームのエラーを避けるため停止する。
            {
                Stop();
                Debug.LogException(e);
                return;
            }
            if (due) Repaint();
        }

        /// <summary>停止预览：清掉流体，把动过的都还原。没在预览时什么都不做。 // Stops the preview: removes the liquid and puts everything it touched back. Does nothing when none is running. // プレビューを停止し、流体を消して変更した状態をすべて元に戻す。プレビュー中でなければ何もしない。</summary>
        public static void Stop()
        {
            if (!IsRunning) return;
            IsRunning = false;
            Liquid2DClock.PreviewStep = 0f;
            for (int i = 0; i < _settings.Length; i++) _settings[i].SetValue(null, _savedSettings[i]);
            Liquid2DSimulation.EditorDestroyInstance();
            foreach (var c in _joined) Leave(c);
            _joined.Clear();
            Repaint();
        }

        // 走完攒下的步。 // Takes the steps that are due. // 溜まったステップを進める。
        private static void CatchUp()
        {
            // 大场景里找一遍组件要几毫秒，所以不是每次都找。 // Looking through a big scene takes a few milliseconds, so not every time. // 大きなシーンを調べるには数ミリ秒かかるため、毎回は行わない。
            if (Liquid2DClock.PreviewTime >= _nextScan)
            {
                ApplyConfigs();
                JoinAll();
                _nextScan = Liquid2DClock.PreviewTime + 0.08;
            }
            double now = EditorApplication.timeSinceStartup;
            // 停了一阵（比如暂停）：期间挪过的碰撞器不能当成一步飞过来的，否则会把流体弹飞。 // After a pause: a collider moved meanwhile must not count as having flown there in one step, or it would fling the liquid away. // しばらく止まっていた場合（一時停止など）：その間に動かしたコライダーが 1 ステップで飛んできたことになり、流体が弾け飛ぶのを防ぐ。
            if (now - _lastSteps > 0.3)
                foreach (var c in _joined) if (c is Liquid2DCollider collider && collider) collider.ResetForPreview();
            for (float step = Liquid2DClock.PreviewStep; _owed >= step && EditorApplication.timeSinceStartup - now < _maxWork; _owed -= step) Step(step);
            _lastSteps = EditorApplication.timeSinceStartup;
        }

        private static void Step(float dt)
        {
            Liquid2DClock.PreviewTime += dt;
            Liquid2DSimulation.Instance.FixedUpdate(); // 先于喷射器，和 Play 里的执行顺序一样。 // Before the spawners, the same order as in Play mode. // スポナーより先（Play モードの実行順と同じ）。
            foreach (var c in _joined)
            {
                if (c is Liquid2DSpawner spawner && spawner && spawner.isActiveAndEnabled) spawner.Step(dt);
                else if (c is Liquid2DRegionSpawner region && region && region.isActiveAndEnabled) region.Refill(dt);
            }
        }

        // 预览中反复套用，改了 Physics Config 也跟着变。 // Applied over and over during the preview, so changes to the Physics Config take effect. // プレビュー中は繰り返し適用するため、Physics Config の変更も反映される。
        private static void ApplyConfigs()
        {
            float step = Time.fixedDeltaTime;
            foreach (var config in Object.FindObjectsByType<Liquid2DPhysicsConfig>(FindObjectsSortMode.None)) step = config.ApplyForPreview(step);
            Liquid2DClock.PreviewStep = step;
            // 这几样要靠 Time.frameCount 或每帧的 Update，编辑模式里没有。 // These rely on Time.frameCount or on Update every frame, which edit mode doesn't have. // これらは Time.frameCount や毎フレームの Update に依存し、編集モードでは使えない。
            Liquid2DSimulation.MaxStepsPerFrame = 0;
            Liquid2DSimulation.GpuAsyncReadback = false;
            Liquid2DSimulation.RenderInterpolation = false;
        }

        private static void JoinAll()
        {
            // 先去掉已经删除的：撤销删除后回来的是另一个对象，却和旧的相等，旧的还在的话它就加不进来。 // Drop deleted ones first: undoing the deletion brings back another object that equals the old one, and it couldn't join while the old one is still listed. // 削除されたものを先に外す：削除の取り消しで戻るのは別のオブジェクトだが古いものと等しいため、残っていると参加できない。
            _joined.RemoveWhere(c =>
            {
                if (c) return false;
                Leave(c);
                return true;
            });
            Join<Liquid2DCollider>(c =>
            {
                c.ResetForPreview();
                // 这两种平时在 OnEnable 里读形状。 // These two read their shapes in OnEnable. // この 2 つは OnEnable で形状を読む。
                if (c is Liquid2DMeshCollider mesh) mesh.RefreshBoundary();
                if (c is Liquid2DCustomCollider custom) custom.RefreshShapes();
                Liquid2DColliderRegistry.Register(c);
            });
            Join<Liquid2DForceFieldSource>(f =>
            {
                if (f is Liquid2DMouseInteractor) return; // 编辑场景时的点击不该搅动流体。 // Clicks made while editing the scene shouldn't stir the liquid. // シーン編集中のクリックで流体をかき回さないように。
                f.EnsureInitialized();
                Liquid2DForceFieldRegistry.Register(f);
            });
            Join<Liquid2DDeadZone>(Liquid2DDeadZoneRegistry.Register);
            Join<Liquid2DInitialParticles>(p => p.Spawn());
            Join<Liquid2DRegionSpawner>(r => r.Start());
            Join<Liquid2DSpawner>(s => s.StartPreview());
        }

        private static void Join<T>(Action<T> enter) where T : MonoBehaviour
        {
            foreach (var c in Object.FindObjectsByType<T>(FindObjectsSortMode.None))
                if (c.isActiveAndEnabled && _joined.Add(c)) enter(c);
        }

        // c 可能已经被删除。 // c may have been deleted. // c は削除済みの場合がある。
        private static void Leave(MonoBehaviour c)
        {
            switch (c)
            {
                case Liquid2DCollider collider:
                    Liquid2DColliderRegistry.Unregister(collider);
                    if (collider) collider.ResetForPreview();
                    break;
                case Liquid2DForceFieldSource field: Liquid2DForceFieldRegistry.Unregister(field); break;
                case Liquid2DDeadZone zone: Liquid2DDeadZoneRegistry.Unregister(zone); break;
                case Liquid2DInitialParticles initial: initial.Clear(); break;
                case Liquid2DRegionSpawner region: region.ResetForPreview(); break;
                case Liquid2DSpawner spawner: spawner.ResetForPreview(); break;
            }
        }

        private static void Repaint()
        {
            SceneView.RepaintAll();
            _repaintGameViews();
        }
    }
#endif
}
