using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static Fs.Liquid2D.Editor.Liquid2DEditorUtility;

namespace Fs.Liquid2D.Editor
{
    /// <summary>
    /// <see cref="Liquid2DInitialParticles"/> 的自定义 Inspector：显示粒子数，Play 时可以把当前的流体存成资产。
    /// Custom inspector for <see cref="Liquid2DInitialParticles"/>: shows the particle count and, in Play mode, saves the current liquid as an asset.
    /// <see cref="Liquid2DInitialParticles"/> のカスタム Inspector：粒子数を表示し、Play 中は現在の流体をアセットとして保存できる。
    /// </summary>
    [CustomEditor(typeof(Liquid2DInitialParticles))]
    public class Liquid2DInitialParticlesEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var component = (Liquid2DInitialParticles)target;
            var asset = component.Particles;
            if (asset) Liquid2DParticleAssetEditor.DrawCount(asset);

            if (!Application.isPlaying)
            {
                if (!asset)
                    EditorGUILayout.HelpBox(L(
                        "还没有粒子资产。进 Play，等流体流到想要的样子，再点这里出现的按钮，就能把它存成资产。",
                        "No particle asset yet. Enter Play mode, let the liquid settle the way you want it, then use the button that appears here to save it as an asset.",
                        "粒子アセットがまだありません。Play に入り、流体が望みの状態になったら、ここに表示されるボタンでアセットとして保存できます。"), MessageType.Info);
                return;
            }

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(!Liquid2DSimulation.HasInstance || Liquid2DSimulation.Instance.Store.Count == 0))
                if (GUILayout.Button(new GUIContent(
                        L("把当前的流体存成资产…", "Save Current Liquid as Asset…", "現在の流体をアセットとして保存…"),
                        L("保存场景里现在的全部流体，坐标相对于这个物体。", "Saves all liquid currently in the scene, relative to this object.", "シーン内の現在の流体をすべて、このオブジェクトに対する相対座標で保存します。"))))
                {
                    AskAndSave(component);
                    GUIUtility.ExitGUI(); // 弹过模态框，这一轮 GUI 不能接着画。 // A modal dialog was shown; this GUI pass can't go on. // モーダルダイアログを表示したため、この GUI パスは続行できない。
                }
        }

        private static void AskAndSave(Liquid2DInitialParticles component)
        {
            string current = AssetDatabase.GetAssetPath(component.Particles), folder = current == "" ? "Assets" : Path.GetDirectoryName(current);
            string path = EditorUtility.SaveFilePanelInProject(
                L("把当前的流体存成资产", "Save Current Liquid as Asset", "現在の流体をアセットとして保存"),
                DefaultName(folder, current == "" ? component.name + " Particles" : Path.GetFileNameWithoutExtension(current)), "asset",
                L("选中已有的粒子资产会换掉它的内容，引用它的地方不受影响。", "Choosing an existing particle asset replaces its contents and keeps references to it intact.", "既存の粒子アセットを選ぶと内容だけが置き換わり、参照は維持されます。"),
                folder);
            if (path != "") Save(component, path);
        }

        // 换成没被占用的名字：一路回车不该盖掉现有的资产，那是撤销不了的。物体名里不能当文件名的字符换成 _，否则 Path 会抛异常。 // A name not in use yet: just pressing Enter must not overwrite an existing asset, which can't be undone. Characters of the object's name that aren't allowed in file names become _; Path would throw on them. // 未使用の名前にする：Enter を押すだけで既存アセットを上書きしないように（元に戻せない）。オブジェクト名のうちファイル名に使えない文字は _ にする（Path が例外を投げるため）。
        private static string DefaultName(string folder, string name)
        {
            name = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
            string free = Path.GetFileNameWithoutExtension(AssetDatabase.GenerateUniqueAssetPath($"{folder}/{name}.asset"));
            return string.IsNullOrEmpty(free) ? name : free;
        }

        private static void Save(Liquid2DInitialParticles component, string path)
        {
            // 等 GPU：编辑器暂停时没有下一帧。 // Waits for the GPU: there is no next frame while the editor is paused. // GPU を待つ：エディターの一時停止中は次のフレームが来ないため。
            Liquid2DSimulation.Instance.CaptureSnapshot(snapshot =>
            {
                if (snapshot == null) return;
                var asset = AssetDatabase.LoadAssetAtPath<Liquid2DParticleAsset>(path);
                bool isNew = !asset;
                if (isNew) asset = CreateInstance<Liquid2DParticleAsset>();
                asset.SetParticles(snapshot, component.transform);
                if (isNew) AssetDatabase.CreateAsset(asset, path);
                EditorUtility.SetDirty(asset);
                AssetDatabase.SaveAssetIfDirty(asset);
                EditorGUIUtility.PingObject(asset);
                string message = L($"已把 {asset.Count} 个粒子存进 {path}。", $"Saved {asset.Count} particles to {path}.", $"{asset.Count} 個の粒子を {path} に保存しました。");
                if (component.Particles != asset) message += L("退出 Play 后，把它拖到本组件的 Particles 上，并关掉原来放出这些流体的喷射器，否则再进 Play 会叠成两份。", " After leaving Play mode, drag it onto Particles of this component and turn off the spawners the liquid came from, or it will be there twice in Play mode.", "Play 終了後、本コンポーネントの Particles にドラッグし、元の流体を出していたスポナーは無効にしてください（そのままだと次の Play で二重になります）。");
                Debug.Log(message, asset);
                if (asset.Descriptors.Any(d => d && !EditorUtility.IsPersistent(d)))
                    Debug.LogWarning(L("有的描述符是运行时创建的，不在工程里，退出 Play 后资产里就没有它了。请在资产的 Inspector 里换成工程里的描述符。",
                        "Some descriptors were created at runtime and are not in the project, so the asset loses them when you leave Play mode. Replace them with descriptors from the project in the asset's Inspector.",
                        "実行時に作成されプロジェクトにない記述子があり、Play を終了するとアセットから失われます。アセットの Inspector でプロジェクト内の記述子に差し替えてください。"), asset);
            }, true);
        }
    }

    /// <summary><see cref="Liquid2DParticleAsset"/> 的自定义 Inspector：描述符表和粒子数。 // Custom inspector for <see cref="Liquid2DParticleAsset"/>: descriptor table and particle count. // <see cref="Liquid2DParticleAsset"/> のカスタム Inspector：記述子表と粒子数。</summary>
    [CustomEditor(typeof(Liquid2DParticleAsset))]
    public class Liquid2DParticleAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            DrawCount((Liquid2DParticleAsset)target);
        }

        internal static void DrawCount(Liquid2DParticleAsset asset)
        {
            EditorGUILayout.LabelField(L("粒子数", "Particle Count", "粒子数"), asset.Count.ToString());
            if (asset.Descriptors.Any(d => !d))
                EditorGUILayout.HelpBox(L("有描述符是空的，用它的粒子不会生成。", "A descriptor is empty; particles using it won't be spawned.", "空の記述子があります。それを使う粒子は生成されません。"), MessageType.Warning);
        }
    }
}
