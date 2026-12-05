using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace UnityEngine.EventSystems
{
    [AddComponentMenu("Event/Standalone Input Module")]
    /// <summary>
    /// A BaseInputModule designed for mouse / keyboard / controller input.
    /// </summary>
    /// <remarks>
    /// Input module for working with, mouse, keyboard, or controller.
    /// </remarks>
    public class StandaloneInputModule : PointerInputModule
    {
        private float m_PrevActionTime;
        private Vector2 m_LastMoveVector;
        private int m_ConsecutiveMoveCount = 0;

        private Vector2 m_LastMousePosition;
        private Vector2 m_MousePosition;

        private GameObject m_CurrentFocusedGameObject;

        private PointerEventData m_InputPointerEvent;

        protected StandaloneInputModule()
        {
        }

        [Obsolete("Mode is no longer needed on input module as it handles both mouse and keyboard simultaneously.", false)]
        public enum InputMode
        {
            Mouse,
            Buttons
        }

        [Obsolete("Mode is no longer needed on input module as it handles both mouse and keyboard simultaneously.", false)]
        public InputMode inputMode
        {
            get { return InputMode.Mouse; }
        }

        [SerializeField]
        private string m_HorizontalAxis = "Horizontal";

        /// <summary>
        /// Name of the vertical axis for movement (if axis events are used).
        /// </summary>
        [SerializeField]
        private string m_VerticalAxis = "Vertical";

        /// <summary>
        /// Name of the submit button.
        /// </summary>
        [SerializeField]
        private string m_SubmitButton = "Submit";

        /// <summary>
        /// Name of the submit button.
        /// </summary>
        [SerializeField]
        private string m_CancelButton = "Cancel";

        [SerializeField]
        private float m_InputActionsPerSecond = 10;

        [SerializeField]
        private float m_RepeatDelay = 0.5f;

        [SerializeField]
        [FormerlySerializedAs("m_AllowActivationOnMobileDevice")]
        [HideInInspector]
        private bool m_ForceModuleActive;

        [Obsolete("allowActivationOnMobileDevice has been deprecated. Use forceModuleActive instead (UnityUpgradable) -> forceModuleActive")]
        public bool allowActivationOnMobileDevice
        {
            get { return m_ForceModuleActive; }
            set { m_ForceModuleActive = value; }
        }

        /// <summary>
        /// Force this module to be active.
        /// </summary>
        /// <remarks>
        /// If there is no module active with higher priority (ordered in the inspector) this module will be forced active even if valid enabling conditions are not met.
        /// </remarks>

        [Obsolete("forceModuleActive has been deprecated. There is no need to force the module awake as StandaloneInputModule works for all platforms")]
        public bool forceModuleActive
        {
            get { return m_ForceModuleActive; }
            set { m_ForceModuleActive = value; }
        }

        /// <summary>
        /// Number of keyboard / controller inputs allowed per second.
        /// </summary>
        public float inputActionsPerSecond
        {
            get { return m_InputActionsPerSecond; }
            set { m_InputActionsPerSecond = value; }
        }

        /// <summary>
        /// Delay in seconds before the input actions per second repeat rate takes effect.
        /// </summary>
        /// <remarks>
        /// If the same direction is sustained, the inputActionsPerSecond property can be used to control the rate at which events are fired. However, it can be desirable that the first repetition is delayed, so the user doesn't get repeated actions by accident.
        /// </remarks>
        public float repeatDelay
        {
            get { return m_RepeatDelay; }
            set { m_RepeatDelay = value; }
        }

        /// <summary>
        /// Name of the horizontal axis for movement (if axis events are used).
        /// </summary>
        public string horizontalAxis
        {
            get { return m_HorizontalAxis; }
            set { m_HorizontalAxis = value; }
        }

        /// <summary>
        /// Name of the vertical axis for movement (if axis events are used).
        /// </summary>
        public string verticalAxis
        {
            get { return m_VerticalAxis; }
            set { m_VerticalAxis = value; }
        }

        /// <summary>
        /// Maximum number of input events handled per second.
        /// </summary>
        public string submitButton
        {
            get { return m_SubmitButton; }
            set { m_SubmitButton = value; }
        }

        /// <summary>
        /// Input manager name for the 'cancel' button.
        /// </summary>
        public string cancelButton
        {
            get { return m_CancelButton; }
            set { m_CancelButton = value; }
        }

        private bool ShouldIgnoreEventsOnNoFocus()
        {
            //modify wac:打包后没焦点就忽略输入；只有编辑器连着 Unity Remote 时例外，失焦也继续收设备输入。
#if UNITY_EDITOR
            return !UnityEditor.EditorApplication.isRemoteConnected;
#else
            return true;
#endif
        }

        public override void UpdateModule()
        {
            /*modify wac:
                01,eventSystem.isFocused：应用/Game 视图当前有没有焦点。切到别的窗口、点编辑器其它面板时会变成 false。
                02,ShouldIgnoreEventsOnNoFocus()：失焦时要不要丢掉输入。
            */
            if (!eventSystem.isFocused && ShouldIgnoreEventsOnNoFocus())//如果没有焦点且要丢掉输入
            {
                //如果正在拖拽，强制抬起鼠标
                if (m_InputPointerEvent != null && m_InputPointerEvent.pointerDrag != null && m_InputPointerEvent.dragging)
                {
                    ReleaseMouse(m_InputPointerEvent, m_InputPointerEvent.pointerCurrentRaycast.gameObject);
                }

                m_InputPointerEvent = null;

                return;
            }

            m_LastMousePosition = m_MousePosition;
            m_MousePosition = input.mousePosition;
        }

        private void ReleaseMouse(PointerEventData pointerEvent, GameObject currentOverGo)
        {
            // 向按下时记下的目标派发 PointerUp
            ExecuteEvents.Execute(pointerEvent.pointerPress, pointerEvent, ExecuteEvents.pointerUpHandler);

            // 从当前悬停物体向上查找抬起瞬间的 Click 接收者
            var pointerClickHandler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(currentOverGo);

            // 抬起目标与按下预定的 Click 目标一致，且仍具备点击资格，才算有效 Click
            if (pointerEvent.pointerClick == pointerClickHandler && pointerEvent.eligibleForClick)
            {
                // 向预定 Click 目标派发 PointerClick
                ExecuteEvents.Execute(pointerEvent.pointerClick, pointerEvent, ExecuteEvents.pointerClickHandler);
            }
            // 正在拖拽时，向当前悬停层级派发 Drop
            if (pointerEvent.pointerDrag != null && pointerEvent.dragging)
            {
                // 从当前悬停物体向上找并执行 IDropHandler
                ExecuteEvents.ExecuteHierarchy(currentOverGo, pointerEvent, ExecuteEvents.dropHandler);
            }

            // 结束本次点击资格
            pointerEvent.eligibleForClick = false;
            // 清空正式的 Down 接收者（写入 lastPress 供下次连击比对）
            pointerEvent.pointerPress = null;
            // 清空射线直接命中的按下物体
            pointerEvent.rawPointerPress = null;
            // 清空预定的 Click 接收者
            pointerEvent.pointerClick = null;

            // 若存在拖拽目标且处于拖拽中，派发 EndDrag
            if (pointerEvent.pointerDrag != null && pointerEvent.dragging)
                ExecuteEvents.Execute(pointerEvent.pointerDrag, pointerEvent, ExecuteEvents.endDragHandler);

            // 结束拖拽状态
            pointerEvent.dragging = false;
            // 清空拖拽目标
            pointerEvent.pointerDrag = null;

            // redo pointer enter / exit to refresh state
            // so that if we moused over something that ignored it before
            // due to having pressed on something else
            // it now gets it.  
            // 当前悬停与 pointerEnter 不一致时，重建 Enter/Exit（解决按下期间悬停被压制的问题）
            if (currentOverGo != pointerEvent.pointerEnter)
            {
                // 先全部 Exit，清空旧悬停链
                HandlePointerExitAndEnter(pointerEvent, null);
                // 再按当前悬停重新走一遍 Enter
                HandlePointerExitAndEnter(pointerEvent, currentOverGo);
            }

            // 缓存本帧指针事件，供模块其它逻辑引用
            m_InputPointerEvent = pointerEvent;
        }

        public override bool ShouldActivateModule()
        {
            if (!base.ShouldActivateModule())
                return false;

            var shouldActivate = m_ForceModuleActive;
            shouldActivate |= input.GetButtonDown(m_SubmitButton);
            shouldActivate |= input.GetButtonDown(m_CancelButton);
            shouldActivate |= !Mathf.Approximately(input.GetAxisRaw(m_HorizontalAxis), 0.0f);
            shouldActivate |= !Mathf.Approximately(input.GetAxisRaw(m_VerticalAxis), 0.0f);
            shouldActivate |= (m_MousePosition - m_LastMousePosition).sqrMagnitude > 0.0f;
            shouldActivate |= input.GetMouseButtonDown(0);

            if (input.touchCount > 0)
                shouldActivate = true;

            return shouldActivate;
        }

        /// <summary>
        /// See BaseInputModule.
        /// </summary>
        public override void ActivateModule()
        {
            if (!eventSystem.isFocused && ShouldIgnoreEventsOnNoFocus())
                return;

            base.ActivateModule();
            m_MousePosition = input.mousePosition;
            m_LastMousePosition = input.mousePosition;

            var toSelect = eventSystem.currentSelectedGameObject;
            if (toSelect == null)
                toSelect = eventSystem.firstSelectedGameObject;

            eventSystem.SetSelectedGameObject(toSelect, GetBaseEventData());
        }

        /// <summary>
        /// See BaseInputModule.
        /// </summary>
        public override void DeactivateModule()
        {
            base.DeactivateModule();
            ClearSelection();
        }

        public override void Process()
        {
            //modify wac:窗口没有焦点且函数返回true，丢掉输入
            if (!eventSystem.isFocused && ShouldIgnoreEventsOnNoFocus())
                return;

            /*modify wac:
                每帧给当前选中的物体发一次 OnUpdateSelected，让它处理键盘，并决定要不要挡住后面的导航/Submit。
                即键盘输入会优先于导航/Submit，让物体能及时处理键盘输入。
            */
            bool usedEvent = SendUpdateEventToSelectedObject();

            // case 1004066 - touch / mouse events should be processed before navigation events in case
            // they change the current selected gameobject and the submit button is a touch / mouse button.

            // touch needs to take precedence because of the mouse emulation layer
            /*modify wac:
                PC 上：没触摸 → ProcessTouchEvents() 为 false → 走 ProcessMouseEvent()（射线、Press、Move、Drag、Click）。
                手机上：有触摸 → 走 ProcessTouchEvents()，不再单独换一个 Touch 模块。
            */
            if (!ProcessTouchEvents() && input.mousePresent)
                ProcessMouseEvent();

            if (eventSystem.sendNavigationEvents)
            {
                //modify wac:如果键盘输入没有被 InputField 吃掉，这帧就走导航/Submit
                if (!usedEvent)
                    usedEvent |= SendMoveEventToSelectedObject();

                if (!usedEvent)
                    SendSubmitEventToSelectedObject();
            }
        }

        private bool ProcessTouchEvents()
        {
            /*modify wac:
                手机上：有触摸 → 走 ProcessTouchEvents()，不再单独换一个 Touch 模块。

                standaloneInputModule 里的 input 来自父类 BaseInputModule 的属性，
                类型是 BaseInput，不是 UnityEngine.Input 本身。第一次访问时，若 EventSystem 物体上没有 BaseInput，会自动加一个。

                touchCount默认实现就是转调引擎旧输入管理器(Input.touchCount),这里的Input是 UnityEngine.Input（Input Manager）
                数值由引擎原生层每帧填:
                操作系统 / 设备
                手指按下、移动、抬起
                    Unity 引擎 Input 模块
                    Input.touchCount = 当前仍在屏幕上的触摸个数
                    Input.GetTouch(i) = 第 i 根手指的 Touch（fingerId、position、phase…）
                        BaseInput.touchCount / GetTouch
                        StandaloneInputModule.ProcessTouchEvents
                
                这个数是引擎统计的 当前手指个数。
                > 0 表示这帧有触摸，Standalone 就走触摸分支并挡住鼠标。
            */
            for (int i = 0; i < input.touchCount; ++i)
            {
                Touch touch = input.GetTouch(i);

                if (touch.type == TouchType.Indirect)
                    continue;

                bool released;
                bool pressed;
                var pointer = GetTouchPointerEventData(touch, out pressed, out released);

                ProcessTouchPress(pointer, pressed, released);

                if (!released)//按住期间的滑和拖
                {
                    ProcessMove(pointer);
                    ProcessDrag(pointer);
                }
                else
                    RemovePointerData(pointer);//这根手指从字典删除
            }
            return input.touchCount > 0;
        }

        /// <summary>
        /// This method is called by Unity whenever a touch event is processed. Override this method with a custom implementation to process touch events yourself.
        /// </summary>
        /// <param name="pointerEvent">Event data relating to the touch event, such as position and ID to be passed to the touch event destination object.</param>
        /// <param name="pressed">This is true for the first frame of a touch event, and false thereafter. This can therefore be used to determine the instant a touch event occurred.</param>
        /// <param name="released">This is true only for the last frame of a touch event.</param>
        /// <remarks>
        /// This method can be overridden in derived classes to change how touch press events are handled.
        /// </remarks>
        
        /*modify wac:
            
        */
        protected void ProcessTouchPress(PointerEventData pointerEvent, bool pressed, bool released)
        {
            var currentOverGo = pointerEvent.pointerCurrentRaycast.gameObject;

            // PointerDown notification
            if (pressed)//重置这次点击的状态
            {
                //允许这次按下变成 Click；后面 Drag 可能把它清掉
                pointerEvent.eligibleForClick = true;
                //按下帧不当成滑动，避免刚触屏就超拖拽阈值
                pointerEvent.delta = Vector2.zero;
                //还没开始拖拽
                pointerEvent.dragging = false;
                //默认要滑过 pixelDragThreshold 才算拖；OnInitializePotentialDrag 里可改
                pointerEvent.useDragThreshold = true;
                //按下时的屏幕坐标，给 ProcessDrag 比位移
                pointerEvent.pressPosition = pointerEvent.position;
                //按下时的射线结果（相机、命中点），拖拽换算用
                pointerEvent.pointerPressRaycast = pointerEvent.pointerCurrentRaycast;

                DeselectIfSelectionChanged(currentOverGo, pointerEvent);

                if (pointerEvent.pointerEnter != currentOverGo)
                {
                    //触摸没有持续 hover，按下时补 Enter
                    // send a pointer enter to the touched element if it isn't the one to select...
                    HandlePointerExitAndEnter(pointerEvent, currentOverGo);
                    pointerEvent.pointerEnter = currentOverGo;
                }

                // search for the control that will receive the press
                // if we can't find a press handler set the press
                // handler to be what would receive a click.
                /*modify wac:
                    用 ExecuteEvents.ExecuteHierarchy 在 currentOverGo 往上找 IPointerDownHandler。
                    找不到就返回 null，默认当 Click。
                */
                //从命中物体沿父节点找第一个能处理 IPointerDownHandler的，找到后立刻调用。
                //返回 实际收到 Down 的那个 GameObject。
                var newPressed = ExecuteEvents.ExecuteHierarchy(currentOverGo, pointerEvent, ExecuteEvents.pointerDownHandler);
                //同样往上找第一个实现IPointerClickHandler的对象，但只定位不调用。
                //找到后直接返回。
                var newClick = ExecuteEvents.GetEventHandler<IPointerClickHandler>(currentOverGo);

                //标准 Button（同物体上 Button = Selectable + IPointerClickHandler）两点都会落在 这一个物体，所以看起来总是相同。
                               
                
                //如果没找到能处理 Down 的，newPressed 就当 Click 处理。
                // didnt find a press handler... search for a click handler
                if (newPressed == null)
                    newPressed = newClick;

                // Debug.Log("Pressed: " + newPressed);

                //记录按下时间，用于计算点击间隔,用于处理双击
                float time = Time.unscaledTime;

                if (newPressed == pointerEvent.lastPress)
                {
                    var diffTime = time - pointerEvent.clickTime;
                    if (diffTime < 0.3f)
                        ++pointerEvent.clickCount;
                    else
                        pointerEvent.clickCount = 1;

                    pointerEvent.clickTime = time;
                }
                else
                {
                    pointerEvent.clickCount = 1;
                }

                //记下三个「这次按下」的目标
                pointerEvent.pointerPress = newPressed;//真正收到 Down 的物体（抬起时对它发 Up）
                pointerEvent.rawPointerPress = currentOverGo;//射线直接打中的 Graphic，即使自己不能收 Down
                pointerEvent.pointerClick = newClick;//按下时找到的 ClickHandler，抬起要比「还是不是它」

                pointerEvent.clickTime = time;//无论是否连点都更新，给下一次 0.3s 窗口用

                /*********************到这里都还没有调用onClick方法*************************/

                // Save the drag handler as well
                pointerEvent.pointerDrag = ExecuteEvents.GetEventHandler<IDragHandler>(currentOverGo);

                if (pointerEvent.pointerDrag != null)
                    ExecuteEvents.Execute(pointerEvent.pointerDrag, pointerEvent, ExecuteEvents.initializePotentialDrag);
            }

            // PointerUp notification
            if (released)
            {
                //01,先执行UP
                // Debug.Log("Executing pressup on: " + pointer.pointerPress);
                ExecuteEvents.Execute(pointerEvent.pointerPress, pointerEvent, ExecuteEvents.pointerUpHandler);

                // Debug.Log("KeyCode: " + pointer.eventData.keyCode);

                // see if we mouse up on the same element that we clicked on...
                var pointerClickHandler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(currentOverGo);

                //02,再决定要不要执行click
                /*modify wac
                    用 抬起时 手指下的物体再找一遍 ClickHandler，必须同时：
                        1,和按下时记下的 pointerClick 是同一个物体
                        2,eligibleForClick 仍为 true（没被 ProcessDrag 取消）
                        才 OnPointerClick → Button 仅左键 → Press() → onClick。
                        滑出按钮再松：两个 handler 不同，不 Click。Canceled 时射线被清空，
                        currentOverGo == null，handler 为 null，也对不上。
                */
                // PointerClick and Drop events
                if (pointerEvent.pointerClick == pointerClickHandler && pointerEvent.eligibleForClick)
                {
                    ExecuteEvents.Execute(pointerEvent.pointerClick, pointerEvent, ExecuteEvents.pointerClickHandler);
                }

                if (pointerEvent.pointerDrag != null && pointerEvent.dragging)
                {
                    ExecuteEvents.ExecuteHierarchy(currentOverGo, pointerEvent, ExecuteEvents.dropHandler);
                }

                pointerEvent.eligibleForClick = false;
                pointerEvent.pointerPress = null;
                pointerEvent.rawPointerPress = null;
                pointerEvent.pointerClick = null;

                if (pointerEvent.pointerDrag != null && pointerEvent.dragging)
                    ExecuteEvents.Execute(pointerEvent.pointerDrag, pointerEvent, ExecuteEvents.endDragHandler);

                pointerEvent.dragging = false;
                pointerEvent.pointerDrag = null;

                // send exit events as we need to simulate this on touch up on touch device
                ExecuteEvents.ExecuteHierarchy(pointerEvent.pointerEnter, pointerEvent, ExecuteEvents.pointerExitHandler);
                pointerEvent.pointerEnter = null;
            }

            m_InputPointerEvent = pointerEvent;
        }

        /// <summary>
        /// Calculate and send a submit event to the current selected object.
        /// </summary>
        /// <returns>If the submit event was used by the selected object.</returns>
        protected bool SendSubmitEventToSelectedObject()
        {
            if (eventSystem.currentSelectedGameObject == null)
                return false;

            var data = GetBaseEventData();
            if (input.GetButtonDown(m_SubmitButton))
                ExecuteEvents.Execute(eventSystem.currentSelectedGameObject, data, ExecuteEvents.submitHandler);

            if (input.GetButtonDown(m_CancelButton))
                ExecuteEvents.Execute(eventSystem.currentSelectedGameObject, data, ExecuteEvents.cancelHandler);
            return data.used;
        }

        private Vector2 GetRawMoveVector()
        {
            Vector2 move = Vector2.zero;
            move.x = input.GetAxisRaw(m_HorizontalAxis);
            move.y = input.GetAxisRaw(m_VerticalAxis);

            if (input.GetButtonDown(m_HorizontalAxis))
            {
                if (move.x < 0)
                    move.x = -1f;
                if (move.x > 0)
                    move.x = 1f;
            }
            if (input.GetButtonDown(m_VerticalAxis))
            {
                if (move.y < 0)
                    move.y = -1f;
                if (move.y > 0)
                    move.y = 1f;
            }
            return move;
        }

        /// <summary>
        /// Calculate and send a move event to the current selected object.
        /// </summary>
        /// <returns>If the move event was used by the selected object.</returns>
        protected bool SendMoveEventToSelectedObject()
        {
            float time = Time.unscaledTime;

            Vector2 movement = GetRawMoveVector();
            if (Mathf.Approximately(movement.x, 0f) && Mathf.Approximately(movement.y, 0f))
            {
                m_ConsecutiveMoveCount = 0;
                return false;
            }

            bool similarDir = (Vector2.Dot(movement, m_LastMoveVector) > 0);

            // If direction didn't change at least 90 degrees, wait for delay before allowing consequtive event.
            if (similarDir && m_ConsecutiveMoveCount == 1)
            {
                if (time <= m_PrevActionTime + m_RepeatDelay)
                    return false;
            }
            // If direction changed at least 90 degree, or we already had the delay, repeat at repeat rate.
            else
            {
                if (time <= m_PrevActionTime + 1f / m_InputActionsPerSecond)
                    return false;
            }

            var axisEventData = GetAxisEventData(movement.x, movement.y, 0.6f);

            if (axisEventData.moveDir != MoveDirection.None)
            {
                ExecuteEvents.Execute(eventSystem.currentSelectedGameObject, axisEventData, ExecuteEvents.moveHandler);
                if (!similarDir)
                    m_ConsecutiveMoveCount = 0;
                m_ConsecutiveMoveCount++;
                m_PrevActionTime = time;
                m_LastMoveVector = movement;
            }
            else
            {
                m_ConsecutiveMoveCount = 0;
            }

            return axisEventData.used;
        }

        protected void ProcessMouseEvent()
        {
            ProcessMouseEvent(0);
        }

        [Obsolete("This method is no longer checked, overriding it with return true does nothing!")]
        protected virtual bool ForceAutoSelect()
        {
            return false;
        }

        /// <summary>
        /// Process all mouse events.
        /// </summary>
        protected void ProcessMouseEvent(int id)
        {
            var mouseData = GetMousePointerEventData(id);
            var leftButtonData = mouseData.GetButtonState(PointerEventData.InputButton.Left).eventData;

            m_CurrentFocusedGameObject = leftButtonData.buttonData.pointerCurrentRaycast.gameObject;

            // Process the first mouse button fully
            ProcessMousePress(leftButtonData);
            ProcessMove(leftButtonData.buttonData);
            ProcessDrag(leftButtonData.buttonData);

            // Now process right / middle clicks
            ProcessMousePress(mouseData.GetButtonState(PointerEventData.InputButton.Right).eventData);
            ProcessDrag(mouseData.GetButtonState(PointerEventData.InputButton.Right).eventData.buttonData);
            ProcessMousePress(mouseData.GetButtonState(PointerEventData.InputButton.Middle).eventData);
            ProcessDrag(mouseData.GetButtonState(PointerEventData.InputButton.Middle).eventData.buttonData);

            if (!Mathf.Approximately(leftButtonData.buttonData.scrollDelta.sqrMagnitude, 0.0f))
            {
                var scrollHandler = ExecuteEvents.GetEventHandler<IScrollHandler>(leftButtonData.buttonData.pointerCurrentRaycast.gameObject);
                ExecuteEvents.ExecuteHierarchy(scrollHandler, leftButtonData.buttonData, ExecuteEvents.scrollHandler);
            }
        }

        protected bool SendUpdateEventToSelectedObject()
        {
            if (eventSystem.currentSelectedGameObject == null)
                return false;

            var data = GetBaseEventData();//拿出一个空的 BaseEventData 并 Reset()
            /*modify wac
                打在选中物体上，调所有实现了IUpdateSelectedHandler.OnUpdateSelected接口的对象，比如InputFiled
                当usedEvent == true 时，本帧不再把方向键当成 UI 导航，也不再把 Enter 当成 Submit。
                
                真正吃这个事件的是 InputField。
                InputField 聚焦后，每帧从 IMGUI 事件队列里拿按键来改文本。结束时 Use()，避免：
                    在输入框里按 WASD / 方向键，焦点跳到别的 Selectable
                    按 Enter 既提交输入框、又触发选中 Button 的 onClick
                    没聚焦就提前 return，不 Use()，方向键导航照常。
                
                EventTrigger 也可以挂 UpdateSelected，自己决定要不要 Use()。

                下面一行代码的意思：
                选中 InputField 且聚焦 → InputField.OnUpdateSelected：从键盘队列取键打字，最后 data.Use()
                选中 Button → Button 没实现这个接口，循环 0 次，空跑，data.used 仍是 false
                挂了 EventTrigger 且监听 UpdateSelected → 走你在 Trigger 里配的回调
            */
            ExecuteEvents.Execute(eventSystem.currentSelectedGameObject, data, ExecuteEvents.updateSelectedHandler);
            return data.used;
        }

        /// <summary>
        /// Calculate and process any mouse button state changes.
        /// </summary>
        protected void ProcessMousePress(MouseButtonEventData data)
        {
            var pointerEvent = data.buttonData;
            var currentOverGo = pointerEvent.pointerCurrentRaycast.gameObject;

            // PointerDown notification
            if (data.PressedThisFrame())//这一帧里，这个鼠标键发生了“按下”.(本帧按下 or 同帧按下又抬起)
            {
                // 标记本次按下有资格形成 Click（拖太远或中途打断后会改成 false）
                pointerEvent.eligibleForClick = true;
                // 按下瞬间清位移，避免把上一帧移动算进这次拖拽
                pointerEvent.delta = Vector2.zero;
                // 新按下，尚未进入拖拽状态
                pointerEvent.dragging = false;
                // 启用拖拽像素阈值（可被 InitializePotentialDrag 关掉）
                pointerEvent.useDragThreshold = true;
                // 记录按下时的屏幕坐标，供拖拽阈值与抬起比对
                pointerEvent.pressPosition = pointerEvent.position;
                pointerEvent.pointerPressRaycast = pointerEvent.pointerCurrentRaycast;

                // 若命中目标的 ISelectHandler 与当前选中不同，先清掉旧选中；真正选谁留给 OnPointerDown
                DeselectIfSelectionChanged(currentOverGo, pointerEvent);

                // search for the control that will receive the press
                // if we can't find a press handler set the press
                // handler to be what would receive a click.
                // 从命中物体向上找并执行 IPointerDownHandler，返回真正吃到 Down 的对象
                var newPressed = ExecuteEvents.ExecuteHierarchy(currentOverGo, pointerEvent, ExecuteEvents.pointerDownHandler);
                // 向上查找能接收 Click 的对象（此处只找，不派发 Click）
                var newClick = ExecuteEvents.GetEventHandler<IPointerClickHandler>(currentOverGo);

                // didnt find a press handler... search for a click handler
                // 没有 Down 实现时，把 press 目标退化成 click 目标，保证抬起/点击链路有锚点
                if (newPressed == null)
                    newPressed = newClick;

                // Debug.Log("Pressed: " + newPressed);

                // 用不缩放时间记录本次点击时刻（连击窗口用）
                float time = Time.unscaledTime;

                // 本次 press 目标与上一次 press 结束记下的目标相同，才可能计入连击
                if (newPressed == pointerEvent.lastPress)
                {
                    // 距上次点击的时间间隔
                    var diffTime = time - pointerEvent.clickTime;
                    // 0.3 秒内连点同一目标：连击计数 +1
                    if (diffTime < 0.3f)
                        ++pointerEvent.clickCount;
                    else
                        // 超时：当作新的单击
                        pointerEvent.clickCount = 1;

                    // 更新连击窗口的时间戳
                    pointerEvent.clickTime = time;
                }
                else
                {
                    // 换了目标：重置为单击
                    pointerEvent.clickCount = 1;
                }

                // 正式的 Down 接收者（抬起时对它发 Up，并参与 Click 判定）
                pointerEvent.pointerPress = newPressed;
                // 射线直接命中的物体，即使它自己不处理 Down
                pointerEvent.rawPointerPress = currentOverGo;
                // 预定的 Click 接收者；抬起时若仍 eligibleForClick 且目标一致才发 Click
                pointerEvent.pointerClick = newClick;

                // 写入本次点击时间
                pointerEvent.clickTime = time;

                // 向上查找拖拽处理器（如 ScrollRect、可拖控件）
                pointerEvent.pointerDrag = ExecuteEvents.GetEventHandler<IDragHandler>(currentOverGo);

                // Save the drag handler as well
                // 有拖拽目标则通知「可能要拖」，实现方可在此调整阈值等
                if (pointerEvent.pointerDrag != null)
                    ExecuteEvents.Execute(pointerEvent.pointerDrag, pointerEvent, ExecuteEvents.initializePotentialDrag);

                // 缓存本帧指针事件，供模块其它逻辑引用
                m_InputPointerEvent = pointerEvent;
            }

            // PointerUp notification
            if (data.ReleasedThisFrame())//这一帧里，这个鼠标键发生了“抬起”.(本帧抬起 or 同帧按下又抬起)
            {
                ReleaseMouse(pointerEvent, currentOverGo);
            }
        }

        protected GameObject GetCurrentFocusedGameObject()
        {
            return m_CurrentFocusedGameObject;
        }
    }
}
