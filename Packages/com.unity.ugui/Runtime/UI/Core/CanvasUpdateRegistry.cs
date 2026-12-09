using System;
using System.Collections.Generic;
using UnityEngine.UI.Collections;

namespace UnityEngine.UI
{
    /// <summary>
    /// Values of 'update' called on a Canvas update.
    /// </summary>
    /// <remarks> If modifying also modify m_CanvasUpdateProfilerStrings to match.</remarks>
    public enum CanvasUpdate
    {
        /// <summary>
        /// Called before layout.
        /// </summary>
        /// 布局前缓存依赖数据
        Prelayout = 0,
        /// <summary>
        /// Called for layout.
        /// </summary>
        /// 真正算布局
        Layout = 1,
        /// <summary>
        /// Called after layout.
        /// </summary>
        /// 布局完成后的二次修正
        PostLayout = 2,
        /// <summary>
        /// Called before rendering.
        /// </summary>
        /// 生成网格、设置材质
        PreRender = 3,
        /// <summary>
        /// Called late, before render.
        /// </summary>
        /// 光标/选区，必须在文字网格之后
        LatePreRender = 4,
        /// <summary>
        /// Max enum value. Always last.
        /// </summary>
        MaxUpdateValue = 5
    }

    /// <summary>
    /// This is an element that can live on a Canvas.
    /// </summary>
    public interface ICanvasElement
    {
        /// <summary>
        /// Rebuild the element for the given stage.
        /// </summary>
        /// <param name="executing">The current CanvasUpdate stage being rebuild.</param>
        void Rebuild(CanvasUpdate executing);

        /// <summary>
        /// Get the transform associated with the ICanvasElement.
        /// </summary>
        Transform transform { get; }

        /// <summary>
        /// Callback sent when this ICanvasElement has completed layout.
        /// </summary>
        void LayoutComplete();

        /// <summary>
        /// Callback sent when this ICanvasElement has completed Graphic rebuild.
        /// </summary>
        void GraphicUpdateComplete();

        /// <summary>
        /// Used if the native representation has been destroyed.
        /// </summary>
        /// <returns>Return true if the element is considered destroyed.</returns>
        bool IsDestroyed();
    }

    /// <summary>
    /// A place where CanvasElements can register themselves for rebuilding.
    /// </summary>
    /* modify wac:
       CanvasUpdateRegistry是个懒单例，不是 Unity 启动时创建的，也没有 RuntimeInitializeOnLoadMethod 或静态构造函数。
       真正new的地方在它的instance属性中，调用时才会创建。

       所有对外静态接口（Register...、IsRebuildingLayout() 等）都会先读 instance。
       所以：第一次有代码碰到这些 API 时，对象就会被创建。

       场景里最常见的第一次是某个 UI 启用。Graphic.OnEnable() 会 SetAllDirty()，
       接着 SetVerticesDirty() / SetLayoutDirty()，从而登记进 Registry。
       ScrollRect、Slider、LayoutGroup 的 OnEnable / SetDirty 也会触发。

       之后 s_Instance 一直活着，代码里没有置回 null。
       域重载（进 Play、脚本编译）才会再走一遍这个懒创建。
    */
    public class CanvasUpdateRegistry
    {
        private static CanvasUpdateRegistry s_Instance;

        private bool m_PerformingLayoutUpdate;
        private bool m_PerformingGraphicUpdate;

        // This list matches the CanvasUpdate enum above. Keep in sync
        private string[] m_CanvasUpdateProfilerStrings = new string[] { "CanvasUpdate.Prelayout", "CanvasUpdate.Layout", "CanvasUpdate.PostLayout", "CanvasUpdate.PreRender", "CanvasUpdate.LatePreRender" };
        private const string m_CullingUpdateProfilerString = "ClipperRegistry.Cull";

        private readonly IndexedSet<ICanvasElement> m_LayoutRebuildQueue = new IndexedSet<ICanvasElement>();
        private readonly IndexedSet<ICanvasElement> m_GraphicRebuildQueue = new IndexedSet<ICanvasElement>();

        /* modify wac:
           CanvasUpdateRegistry的构造函数中，注册了willRenderCanvases事件，会在每次渲染前调用PerformUpdate。
           Canvas.willRenderCanvases 是引擎在即将绘制所有 Canvas 之前发的事件.
        */
        protected CanvasUpdateRegistry()
        {
            Canvas.willRenderCanvases += PerformUpdate;
        }

        /// <summary>
        /// Get the singleton registry instance.
        /// </summary>
        public static CanvasUpdateRegistry instance
        {
            get
            {
                if (s_Instance == null)
                    s_Instance = new CanvasUpdateRegistry();
                return s_Instance;
            }
        }

        private bool ObjectValidForUpdate(ICanvasElement element)
        {
            var valid = element != null;

            var isUnityObject = element is Object;
            if (isUnityObject)
                valid = (element as Object) != null; //Here we make use of the overloaded UnityEngine.Object == null, that checks if the native object is alive.

            return valid;
        }

        private void CleanInvalidItems()
        {
            // So MB's override the == operator for null equality, which checks
            // if they are destroyed. This is fine if you are looking at a concrete
            // mb, but in this case we are looking at a list of ICanvasElement
            // this won't forward the == operator to the MB, but just check if the
            // interface is null. IsDestroyed will return if the backend is destroyed.

            var layoutRebuildQueueCount = m_LayoutRebuildQueue.Count;
            for (int i = layoutRebuildQueueCount - 1; i >= 0; --i)
            {
                var item = m_LayoutRebuildQueue[i];
                if (item == null)
                {
                    m_LayoutRebuildQueue.RemoveAt(i);
                    continue;
                }

                if (item.IsDestroyed())
                {
                    m_LayoutRebuildQueue.RemoveAt(i);
                    item.LayoutComplete();
                }
            }

            var graphicRebuildQueueCount = m_GraphicRebuildQueue.Count;
            for (int i = graphicRebuildQueueCount - 1; i >= 0; --i)
            {
                var item = m_GraphicRebuildQueue[i];
                if (item == null)
                {
                    m_GraphicRebuildQueue.RemoveAt(i);
                    continue;
                }

                if (item.IsDestroyed())
                {
                    m_GraphicRebuildQueue.RemoveAt(i);
                    item.GraphicUpdateComplete();
                }
            }
        }

        private static readonly Comparison<ICanvasElement> s_SortLayoutFunction = SortLayoutList;
        private void PerformUpdate()
        {
            //UISystemProfilerApi 是 UGUI 自己的采样，Profiler 里能看到 Layout 块。
            UISystemProfilerApi.BeginSample(UISystemProfilerApi.SampleType.Layout);
            //先把已销毁对象踢掉，避免后面 Rebuild / Sort 撞到死引用
            CleanInvalidItems();

            m_PerformingLayoutUpdate = true;//设置布局开启状态

            //按 ParentCount 升序，祖先 root 先于嵌套 root
            //s_SortLayoutFunction 是静态缓存的委托，避免每帧分配 Comparison<>。
            m_LayoutRebuildQueue.Sort(s_SortLayoutFunction);

            //布局阶段01，依次 Prelayout(0)、Layout(1)、PostLayout(2)。
            // 整队先跑完一个阶段，再进下一阶段
            for (int i = 0; i <= (int)CanvasUpdate.PostLayout; i++)
            {
                //Unity Profiler 里能拆开看这三个阶段耗时。字符串数组必须和 enum 对齐
                UnityEngine.Profiling.Profiler.BeginSample(m_CanvasUpdateProfilerStrings[i]);

                //内层 j 遍历当前启用段
                for (int j = 0; j < m_LayoutRebuildQueue.Count; j++)
                {
                    var rebuild = m_LayoutRebuildQueue[j];
                    try
                    {
                        //接口引用可能还在，但 Unity 原生对象已 Destroy，要跳过
                        if (ObjectValidForUpdate(rebuild))
                            rebuild.Rebuild((CanvasUpdate)i);//业务入口。Registry 自己不算布局，只按阶段喊一声
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e, rebuild.transform);
                    }
                }
                UnityEngine.Profiling.Profiler.EndSample();
                /*
                  各阶段谁真正做事：
                  Prelayout：ScrollRect.UpdateCachedData()；编辑器里 Slider/Toggle 补事件；
                  Layout：LayoutRebuilder 横/竖 Calculate + SetLayout；
                  PostLayout：ScrollRect 更新 Bounds、滚动条；
                */
            }

            //布局阶段02，挨个告诉每个元素「布局批次结束」。LayoutRebuilder 在这里还池
            for (int i = 0; i < m_LayoutRebuildQueue.Count; ++i)
                m_LayoutRebuildQueue[i].LayoutComplete();

            //List + Dictionary 清空。脏标记是一次性的，下一帧要重建必须重新 Register。
            m_LayoutRebuildQueue.Clear();
            m_PerformingLayoutUpdate = false;//布局锁解开
            //Layout 采样结束
            UISystemProfilerApi.EndSample(UISystemProfilerApi.SampleType.Layout);

            UISystemProfilerApi.BeginSample(UISystemProfilerApi.SampleType.Render);

            // now layout is complete do culling...
            UnityEngine.Profiling.Profiler.BeginSample(m_CullingUpdateProfilerString);
            //裁剪（夹在两段中间）
            //布局已经把最终矩形算出来了，网格还没生成。这时 RectMask2D 等 IClipper 做裁剪。
            //被 cull 的 Graphic 后面 Rebuild 会直接 return，省掉网格生成。
            ClipperRegistry.instance.Cull();
            UnityEngine.Profiling.Profiler.EndSample();

            m_PerformingGraphicUpdate = true;//设置生成网格开启状态

            //PreRender 生成网格和材质；LatePreRender 给 InputField 光标/选区（必须在文字网格之后）
            for (var i = (int)CanvasUpdate.PreRender; i < (int)CanvasUpdate.MaxUpdateValue; i++)
            {
                UnityEngine.Profiling.Profiler.BeginSample(m_CanvasUpdateProfilerStrings[i]);
                for (var k = 0; k < m_GraphicRebuildQueue.Count; k++)
                {
                    try
                    {
                        var element = m_GraphicRebuildQueue[k];
                        if (ObjectValidForUpdate(element))
                            element.Rebuild((CanvasUpdate)i);
                    }
                    catch (Exception e)
                    {
                        Debug.LogException(e, m_GraphicRebuildQueue[k].transform);
                    }
                }
                UnityEngine.Profiling.Profiler.EndSample();
            }

            //Graphic 阶段02，挨个告诉每个元素「生成网格批次结束」,默认空实现，留给扩展
            for (int i = 0; i < m_GraphicRebuildQueue.Count; ++i)
                m_GraphicRebuildQueue[i].GraphicUpdateComplete();

            m_GraphicRebuildQueue.Clear();
            m_PerformingGraphicUpdate = false;
            UISystemProfilerApi.EndSample(UISystemProfilerApi.SampleType.Render);
        }

        //少的排前面 = 更靠近场景根的先布局。
        //多个 layout root 同时 dirty 时，外层 LayoutGroup 先定宽高，内层才能按最终父尺寸算。
        //单个 root 内部的自底向上 / 自顶向下不在这里
        private static int ParentCount(Transform child)
        {
            if (child == null)
                return 0;

            var parent = child.parent;
            int count = 0;
            while (parent != null)
            {
                count++;
                parent = parent.parent;
            }
            return count;
        }

        private static int SortLayoutList(ICanvasElement x, ICanvasElement y)
        {
            Transform t1 = x.transform;
            Transform t2 = y.transform;

            return ParentCount(t1) - ParentCount(t2);
        }

        /// <summary>
        /// Try and add the given element to the layout rebuild list.
        /// Will not return if successfully added.
        /// </summary>
        /// <param name="element">The element that is needing rebuilt.</param>
        //登记布局脏,等待下次布局时重建,只转发，丢掉返回值。调用方只想说「这个东西布局脏了」，不关心它是不是已经在队列里。
        public static void RegisterCanvasElementForLayoutRebuild(ICanvasElement element)
        {
            instance.InternalRegisterCanvasElementForLayoutRebuild(element);
        }

        /// <summary>
        /// Try and add the given element to the layout rebuild list.
        /// </summary>
        /// <param name="element">The element that is needing rebuilt.</param>
        /// <returns>
        /// True if the element was successfully added to the rebuilt list.
        /// False if either already inside a Graphic Update loop OR has already been added to the list.
        /// </returns>
        /* modify wac:
           把 Internal 的 bool 交出去。LayoutRebuilder.MarkLayoutRootForRebuild 必须知道成败：
                
            true：这个 LayoutRebuilder 进队了，等 LayoutComplete 再还回对象池
            false：同一个 RectTransform 已经在队里（Equals/GetHashCode 按 transform），立刻 Release，避免泄漏

        */
        public static bool TryRegisterCanvasElementForLayoutRebuild(ICanvasElement element)
        {
            return instance.InternalRegisterCanvasElementForLayoutRebuild(element);
        }

        private bool InternalRegisterCanvasElementForLayoutRebuild(ICanvasElement element)
        {
            /* modify wac:
               IndexedSet 用 Dictionary 查，O(1)。已在队里就失败，防止同一元素一帧登记 N 次
               Contains 查的是 transform，Equals 查的是所有字段。
               不等于的两种情况：
                1. 同一个 RectTransform ，布局逻辑不一样（字段不一样）
                2. 两个不同的 RectTransform，transform 相同（Equals 查的是所有字段）
            */
            if (m_LayoutRebuildQueue.Contains(element))
                return false;

            /* TODO: this likely should be here but causes the error to show just resizing the game view (case 739376)
            if (m_PerformingLayoutUpdate)
            {
                Debug.LogError(string.Format("Trying to add {0} for layout rebuild while we are already inside a layout rebuild loop. This is not supported.", element));
                return false;
            }*/

            //再做一次去重后插入。前面 Contains 已经拦过，这里主要是真正写入 List+Dictionary。
            //成功返回 true
            return m_LayoutRebuildQueue.AddUnique(element);
        }

        /// <summary>
        /// Try and add the given element to the rebuild list.
        /// Will not return if successfully added.
        /// </summary>
        /// <param name="element">The element that is needing rebuilt.</param>
        public static void RegisterCanvasElementForGraphicRebuild(ICanvasElement element)
        {
            instance.InternalRegisterCanvasElementForGraphicRebuild(element);
        }

        /// <summary>
        /// Try and add the given element to the rebuild list.
        /// </summary>
        /// <param name="element">The element that is needing rebuilt.</param>
        /// <returns>
        /// True if the element was successfully added to the rebuilt list.
        /// False if either already inside a Graphic Update loop OR has already been added to the list.
        /// </returns>
        public static bool TryRegisterCanvasElementForGraphicRebuild(ICanvasElement element)
        {
            return instance.InternalRegisterCanvasElementForGraphicRebuild(element);
        }

        private bool InternalRegisterCanvasElementForGraphicRebuild(ICanvasElement element)
        {
            //硬禁止在生成网格/刷材质时再往 graphic 队列塞东西。
            //Rebuild(PreRender) 里改顶点再 SetVerticesDirty 会重入，网格状态会乱
            //和布局的关键差别：布局循环中允许再登记（只是本帧不跑），graphic 循环中直接拒绝。
            if (m_PerformingGraphicUpdate)
            {
                Debug.LogError(string.Format("Trying to add {0} for graphic rebuild while we are already inside a graphic rebuild loop. This is not supported.", element));
                return false;
            }

            return m_GraphicRebuildQueue.AddUnique(element);
        }

        /// <summary>
        /// Remove the given element from both the graphic and the layout rebuild lists.
        /// </summary>
        /// <param name="element"></param>
        /// 注销：删掉 vs 禁用
        /// 两者都从 layout 队列 + graphic 队列 各处理一次，
        /// 因为一个 ICanvasElement（尤其是 Graphic）可能同时在两队里。
        public static void UnRegisterCanvasElementForRebuild(ICanvasElement element)
        {
            instance.InternalUnRegisterCanvasElementForLayoutRebuild(element);
            instance.InternalUnRegisterCanvasElementForGraphicRebuild(element);
        }

        /// <summary>
        /// Disable the given element from both the graphic and the layout rebuild lists.
        /// </summary>
        /// <param name="element"></param>
        /// 组件只是 OnDisable，对象还活着，很快可能再 OnEnable。
        /// IndexedSet.DisableItem 把它挪到「启用段」后面，Count 看不到它，但 Dictionary 条目还在。
        /// 再 Enable 时 AddUnique 会走到已存在分支并 EnableItem，不用重新分配。
        public static void DisableCanvasElementForRebuild(ICanvasElement element)
        {
            instance.InternalDisableCanvasElementForLayoutRebuild(element);
            instance.InternalDisableCanvasElementForGraphicRebuild(element);
        }

        private void InternalUnRegisterCanvasElementForLayoutRebuild(ICanvasElement element)
        {
            if (m_PerformingLayoutUpdate)
            {
                Debug.LogError(string.Format("Trying to remove {0} from rebuild list while we are already inside a rebuild loop. This is not supported.", element));
                return;
            }
            //通知「你的布局重建结束了」。对 LayoutRebuilder 这就是 s_Rebuilders.Release(this)，必须还池。
            // 对 Graphic 是空实现
            element.LayoutComplete();
            instance.m_LayoutRebuildQueue.Remove(element);//真正删除元素，对象永久离开
        }

        private void InternalUnRegisterCanvasElementForGraphicRebuild(ICanvasElement element)
        {
            if (m_PerformingGraphicUpdate)
            {
                Debug.LogError(string.Format("Trying to remove {0} from rebuild list while we are already inside a rebuild loop. This is not supported.", element));
                return;
            }
            element.GraphicUpdateComplete();
            instance.m_GraphicRebuildQueue.Remove(element);//真正删除元素,对象永久离开
        }

        private void InternalDisableCanvasElementForLayoutRebuild(ICanvasElement element)
        {
            if (m_PerformingLayoutUpdate)
            {
                Debug.LogError(string.Format("Trying to remove {0} from rebuild list while we are already inside a rebuild loop. This is not supported.", element));
                return;
            }

            element.LayoutComplete();
            instance.m_LayoutRebuildQueue.DisableItem(element);//只是禁用，对象还在队列里
        }

        private void InternalDisableCanvasElementForGraphicRebuild(ICanvasElement element)
        {
            if (m_PerformingGraphicUpdate)
            {
                Debug.LogError(string.Format("Trying to remove {0} from rebuild list while we are already inside a rebuild loop. This is not supported.", element));
                return;
            }
            element.GraphicUpdateComplete();
            instance.m_GraphicRebuildQueue.DisableItem(element);//只是禁用，对象还在队列里
        }

        /// <summary>
        /// Are graphics layouts currently being calculated..
        /// </summary>
        /// <returns>True if the rebuild loop is CanvasUpdate.Prelayout, CanvasUpdate.Layout or CanvasUpdate.Postlayout</returns>
        public static bool IsRebuildingLayout()
        {
            return instance.m_PerformingLayoutUpdate;
        }

        /// <summary>
        /// Are graphics currently being rebuild.
        /// </summary>
        /// <returns>True if the rebuild loop is CanvasUpdate.PreRender or CanvasUpdate.Render</returns>
        public static bool IsRebuildingGraphics()
        {
            return instance.m_PerformingGraphicUpdate;
        }
    }
}
