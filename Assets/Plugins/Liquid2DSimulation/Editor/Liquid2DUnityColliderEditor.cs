using System.Collections.Generic;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using static Fs.Liquid2D.Editor.Liquid2DEditorUtility;

namespace Fs.Liquid2D.Editor
{
    /// <summary>
    /// <see cref="Liquid2DUnityCollider"/> 的自定义 Inspector：挡不住流体时说明原因，形状太多时提示合并。
    /// Custom inspector for <see cref="Liquid2DUnityCollider"/>: explains why nothing blocks the liquid, and suggests merging when there are too many shapes.
    /// <see cref="Liquid2DUnityCollider"/> のカスタム Inspector：流体を止められない理由を示し、形状が多すぎる場合は統合を勧める。
    /// </summary>
    [CustomEditor(typeof(Liquid2DUnityCollider))]
    [CanEditMultipleObjects]
    public class Liquid2DUnityColliderEditor : UnityEditor.Editor
    {
        private const int _manyShapes = 500; // Tilemap 一格一个形状，改一格就要全部重读、重新拼一遍。 // A Tilemap has one shape per tile, and changing one tile re-reads and re-merges them all. // Tilemap はタイルごとに 1 形状で、1 つ変えるだけで全体を読み直して統合し直す。
        private const double _refreshInterval = 0.25; // 秒。Play 时 Inspector 每帧重绘，不用每帧都算。 // Seconds; the Inspector repaints every frame in Play mode. // 秒。再生中は毎フレーム再描画されるため間引く。

        private static readonly List<Liquid2DColliderData> _data = new List<Liquid2DColliderData>();
        private static readonly List<float2> _points = new List<float2>();

        private string _message;
        private MessageType _type;
        private double _nextRefreshTime;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (targets.Length > 1) return; // 各物体情况不同，多选时不显示。 // Differs per object, so hidden in multi-edit. // オブジェクトごとに異なるため複数選択では表示しない。
            // 只在 Layout 时刷新：Repaint 时提示突然出现或消失，GUI 会报错。编辑模式不间隔，改完马上看得到。 // Refresh only during Layout: a message that appears or disappears during Repaint makes the GUI throw. No interval in edit mode, so changes show at once. // Layout 時のみ更新（Repaint 中に表示が増減すると GUI がエラーになる）。編集モードでは間引かず、変更をすぐ反映する。
            if (Event.current.type == EventType.Layout && (!Application.isPlaying || EditorApplication.timeSinceStartup >= _nextRefreshTime))
            {
                _nextRefreshTime = EditorApplication.timeSinceStartup + _refreshInterval;
                Refresh((Liquid2DUnityCollider)target);
            }
            if (_message != null) EditorGUILayout.HelpBox(_message, _type);
        }

        private void Refresh(Liquid2DUnityCollider collider)
        {
            _message = null;
            if (!collider.isActiveAndEnabled) return; // 没激活的物体和 Project 里的预制体，Unity 不给形状，无从判断。 // Unity has no shapes for inactive objects and prefab assets, so there is nothing to judge. // 非アクティブなオブジェクトやプレハブアセットには形状がなく判断できない。

            _data.Clear();
            _points.Clear();
            collider.FillAll(_data, _points); // 求解器用的就是这些形状。 // Exactly the shapes the solver uses. // ソルバーが使う形状そのもの。
            bool hasCollider = collider.TryGetComponent(out Collider2D _);
            bool hasSprite = collider.TryGetComponent(out SpriteRenderer sprite) && sprite.sprite;
            int unmerged = 0;
            foreach (var c in collider.GetComponents<Collider2D>()) if (!(c is CompositeCollider2D) && !c.isTrigger) unmerged += c.shapeCount;

            _type = MessageType.Warning;
            if (_data.Count == 0 && hasCollider)
                _message = L(
                    "这个物体上的 Collider2D 现在都不挡流体：它们是触发器、已禁用、刚体没有勾选 Simulated、还没有形状（空的 Tilemap、缩放为 0），或者已经并进别的物体上的 CompositeCollider2D（这时请把本组件加到 CompositeCollider2D 所在的物体上）。",
                    "None of the Collider2Ds on this object blocks the liquid right now: they are triggers, disabled, on a body with Simulated off, without any shape yet (an empty Tilemap, a scale of 0), or merged into a CompositeCollider2D on another object (add this component to the object with the CompositeCollider2D instead).",
                    "このオブジェクトの Collider2D は現在どれも流体を止めません：トリガー、無効、剛体の Simulated がオフ、まだ形状がない（空の Tilemap、スケール 0）、または別のオブジェクトの CompositeCollider2D に統合済みです（その場合は CompositeCollider2D のあるオブジェクトに本コンポーネントを追加してください）。");
            else if (_data.Count == 0 && hasSprite)
                _message = L(
                    "这张图片没有物理形状，挡不住流体。请在图片的导入设置里勾选 Generate Physics Shape，或在 Sprite Editor 的 Custom Physics Shape 里画一个，也可以给物体加一个 Collider2D。",
                    "This sprite has no physics shape, so it can't block the liquid. Turn on Generate Physics Shape in the texture's import settings, draw one under Custom Physics Shape in the Sprite Editor, or add a Collider2D.",
                    "このスプライトには物理形状がないため流体を止められません。テクスチャのインポート設定で Generate Physics Shape をオンにするか、Sprite Editor の Custom Physics Shape で作成するか、Collider2D を追加してください。");
            else if (_data.Count == 0)
                _message = L(
                    "这个物体上没有 Collider2D，也没有带图片的 SpriteRenderer，挡不住流体。请在同一个物体上加一个 Collider2D（不读子物体）。",
                    "This object has neither a Collider2D nor a SpriteRenderer with a sprite, so nothing blocks the liquid. Add a Collider2D to this same object (children are not read).",
                    "このオブジェクトには Collider2D もスプライト付きの SpriteRenderer もないため、流体を止められません。同じオブジェクトに Collider2D を追加してください（子オブジェクトは対象外）。");
            else if (unmerged > _manyShapes)
                _message = L(
                    $"这里有 {unmerged} 个还没合并的形状（Tilemap 一格一个），每改一格都要全部重新拼一遍，会卡顿。Tilemap 请加上 CompositeCollider2D，把 Geometry Type 改成 Polygons，并让 TilemapCollider2D 并进去（Unity 6：Composite Operation 选 Merge；2022.3：勾选 Used By Composite），再把自动加上的 Rigidbody2D 改成 Static。",
                    $"There are {unmerged} unmerged shapes here (a Tilemap has one per tile), and every change to a tile merges all of them again, which causes hitches. For a Tilemap, add a CompositeCollider2D, set its Geometry Type to Polygons, and merge the TilemapCollider2D into it (Unity 6: set Composite Operation to Merge; 2022.3: tick Used By Composite); then set the Rigidbody2D that was added along with it to Static.",
                    $"統合されていない形状が {unmerged} 個あります（Tilemap はタイルごとに 1 個）。タイルを 1 つ変えるたびに全体を統合し直すため、カクつきます。Tilemap には CompositeCollider2D を追加して Geometry Type を Polygons にし、TilemapCollider2D を統合してください（Unity 6：Composite Operation を Merge、2022.3：Used By Composite をオン）。同時に追加される Rigidbody2D は Static に変更してください。");
            else if (!hasCollider)
            {
                _type = MessageType.Info;
                _message = L(
                    "物体上没有 Collider2D，用的是图片的物理形状。",
                    "There is no Collider2D on this object, so the sprite's physics shape is used.",
                    "Collider2D がないため、スプライトの物理形状を使っています。");
            }
        }
    }
}
