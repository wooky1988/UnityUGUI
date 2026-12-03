# Unity 多相机绘制与叠画

> 适用范围：以 **Built-in** 为主（本工程 `GraphicsSettings` 未挂自定义管线）。URP 对照见文末。  
> 和《Unity-渲染队列说明》的边界：**Render Queue 管单相机内部阶段；本文管多台相机谁先写、同目标时怎么叠。**

---

## 1. 三句话结论

1. **一帧会算完所有启用且需要出图的相机**（各裁一次、各画一次）；`Update` 等逻辑仍只跑一遍。  
2. **`Camera.depth` 只决定写入顺序**：小的先画，大的后画。它不自动等于「后一台盖在前一台上面」。  
3. **同 Display / 同 RT 时，叠不叠、挡不挡，看后一台的 Clear Flags**（以及视口、Culling Mask）。新建相机默认是 Skybox，**默认是后画的把前面抹掉，不是往上叠。**

---

## 2. 一帧里相机怎么跑

逻辑一次，渲染按相机台数乘上去：

```
Update / LateUpdate（全场景一次）
  → 渲染阶段
       通常：先画绑了 targetTexture 的相机，再画输出到 Display 的相机
       同一目标内：按 Camera.depth 从小到大
         相机A：OnPreCull → Cull → OnPreRender → 画 → OnPostRender / OnRenderImage
         相机B：整套再来一遍
         …
  → Present，本帧结束
```

要点：

- 一台相机 **整套做完** 才换下一台，不是所有相机先一起 Cull 再一起画。  
- 未启用、没有有效输出目标、或只靠 `Camera.Render()` 手动调用的相机，**不进**自动循环。  
- 同一物体被几台相机的 Culling Mask 看到，这一帧就可能被 **Draw 几次**。多相机贵，主要贵在这里。

| 东西 | 一帧几次 |
|---|---|
| `Update` / `LateUpdate` / 物理 | **一次** |
| 视锥裁剪 / 遮挡剔除 | **每台相机一次** |
| 物体真正被 Draw | 被几台相机看到，就几次 |
| `OnPreCull` / `OnPreRender` / `OnPostRender` / `OnRenderImage` | **每台相机一套** |
| `OnWillRenderObject` | 对该物体可见的每台相机各一次 |

---

## 3. depth 管顺序，不管遮挡

同 `targetDisplay`、未绑 `targetTexture` 时，多台相机 **共用同一块颜色 / 深度缓冲**，按 `depth` 依次写入：

```
depth 小 → 先写 framebuffer
depth 大 → 再写同一块缓冲
```

文档里说「depth 大的画在上面」，意思是 **后写入**。像素最终谁留下，还要看：

- 后一台开画前 **清不清** 颜色 / 深度（Clear Flags）  
- 物体自己的 **Z-Test / Z-Write / 混合**  
- `Camera.rect` 是否只覆盖一块视口  
- Culling Mask 画了哪些层  

`depth` 相同：顺序不稳定，不要依赖。

---

## 4. 同目标叠画：Clear Flags 才是开关

后一台相机开画前，按自己的 Clear Flags 处理这块缓冲：

| 后一台 Clear Flags | 颜色 | 深度 | 结果 |
|---|---|---|---|
| **Skybox / Solid Color**（新建相机默认 Skybox） | 清 | 清 | **前一台被擦掉**。视口全屏时等于没叠 |
| **Depth Only** | 留 | 清 | 前一台画面还在；后一台 **一律盖在上面**，不再和前一台做 3D 遮挡 |
| **Don't Clear** | 留 | 留 | 后一台继续对前一台留下的 depth 做 Z-Test，**才可能跨相机遮挡** |

### 三种用法怎么选

**A. 真·叠层（HUD / FPS 枪，最常用）**

- 场景相机：`depth = 0`，Skybox / Solid Color  
- 枪 / UI 相机：`depth = 1`，**Depth Only**，Culling Mask 只画对应层  

颜色保留、深度扔掉。枪再近、再穿墙，也会整块盖在场景上。

**B. 想跨相机做 3D 遮挡**

- 后一台 **Don't Clear**  
- 这一帧里 **最先画的那台** 仍必须清屏，否则拖影（Don't Clear 连上一帧也不清）  
- 深度是各相机自己的 clip 空间：near/far、FOV、机位不一致时 Z **不可比**，遮挡会错  
- 只适合几乎同一机位、同一套投影、只是 Culling Mask 不同。**不是默认行为**

**C. 分屏 / 小窗**

- 改 `Camera.rect`，Clear Flags 只影响这块矩形  
- 小地图更常见的是另开 RT，而不是和主相机抢同一 Display  

### 想要什么 → 怎么配

| 想要的 | 做法 |
|---|---|
| 后一台整屏替换前一台 | 默认 Skybox / Solid Color |
| 后一台盖在前一台上面（不做 3D 遮挡） | 后一台 **Depth Only** + 更大 `depth` |
| 两台相机的物体按远近互相挡 | 后一台 **Don't Clear**，且投影 / 机位能共用 depth |
| 分屏、小窗 | 改 `rect`；或输出到不同 Display / RT |

---

## 5. 输出目标：先问「画到哪」

| 输出 | 上屏方式 |
|---|---|
| `targetTexture == null`，同一 `targetDisplay` | 直接写入该 Display 的 framebuffer，按上面规则叠 |
| 绑了 `targetTexture` | **不直接上屏**；需 UI RawImage / 材质采样，再被某台上屏相机画上去 |
| 不同 `targetDisplay` | 各写各的屏，互不遮挡 |

最终屏幕上看到的：所有 **输出到该 Display、未绑 RT** 的相机，按顺序写入后的结果。

---

## 6. 和 Render Queue 不要混

| 概念 | 层级 | 管什么 |
|---|---|---|
| **Render Queue** | 单相机内部 | 物体分阶段（Background → Geometry → …） |
| **Camera.depth** | 多相机之间 | 谁先写目标 |
| **Clear Flags** | 多相机、同目标 | 后一台开画前清什么；叠不叠、挡不挡 |
| **targetTexture / Display** | 输出 | 画到哪块缓冲 |

单相机里：不透明最终遮挡仍以 **深度** 为准。  
多相机之间：没有「自动按世界空间远近合成」；除非后一台 Don't Clear 且深度可比。

---

## 7. URP 对照（本工程当前不是 URP）

- 顺序键是 **Priority**，不是 `Camera.depth`。  
- **Base**：相当于一次完整相机；同目标时 Priority 高的后画。  
- **Overlay**：挂在某个 Base 的 Camera Stack 里，**写同一目标、不清颜色**，深度可清。这是管线提供的「相机级叠画」，对应 Built-in 里「后一台 Depth Only」。  
- Overlay 仍发生在 **同一帧**，是该 Base 后面的额外 Pass，不是下一帧。

---

## 8. 速查问答

**Q：多台相机按 depth 从小到大画，同 Display 时默认会往上叠吗？**  
A：不会。depth 只定顺序。默认 Clear Flags = Skybox，后一台会清颜色和深度，把前一台抹掉。要叠，后一台改 Depth Only（盖住）或 Don't Clear（可能互相挡）。

**Q：一帧会不会算多台相机？**  
A：会。启用且需要出图的每台都 Cull + 画一遍。逻辑脚本仍是一帧一次。

**Q：depth 大的一定挡住 depth 小的吗？**  
A：不一定。Depth Only 时后画的不透明会盖住前面；Don't Clear 时走 Z-Test，远的仍可能被近的挡住；Skybox/Solid Color 时前面根本没留下。

**Q：为什么 FPS 枪要单独一台相机？**  
A：场景相机先画；枪相机 Depth Only，清掉场景深度，枪不会被墙做 Z-Test 裁进墙里。

**Q：Don't Clear 能不能当「两台相机合成一台」？**  
A：只有机位 / 投影几乎一致时深度才可比。再叠加「第一台必须清屏」，否则拖影。一般不要用它做 overlay。

---

## 9. 记忆口诀

1. **一帧多相机：逻辑一次，渲染按台数加倍**  
2. **depth 管先后，Clear Flags 管叠不叠**  
3. **默认 Skybox = 后画抹掉前面，不是往上叠**  
4. **要盖住：Depth Only；要互相挡：Don't Clear 且深度可比**  
5. **Queue 管单相机内；多相机上屏另算**
