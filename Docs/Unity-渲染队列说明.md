# Unity 渲染队列（Render Queue）说明

> 适用范围：Built-in / URP 通用概念（以 URP 项目为主时可对照文中 URP 小节）。  
> 目的：解答「渲染队列是什么、为什么要有、有哪些、如何确定、和遮挡/排序是什么关系」。  
> 和引擎步骤、LightMode、Pass 匹配的关系见 [Unity-ShaderPass介绍](./Unity-ShaderPass介绍.md)。

---

## 1. 一句话定义

**渲染队列（Render Queue）是材质上的一个整数排序键，用来把物体分成若干「绘制大阶段」。**  
同一台相机往某个 Render Target 画时：先按队列从小到大画完各大阶段，再在阶段内部用深度、距离、Sorting Layer 等规则精排。

它解决的是：**哪一类东西必须整批先于另一类画**；不负责「多相机谁先上屏」（那是 Camera Depth / URP Priority / Camera Stack 的事）。

---

## 2. 为什么要有渲染队列

一次相机绘制里，物体类型和正确画法互相冲突：

| 需求 | 若没有队列 |
|---|---|
| 不透明先画，便于 Early-Z / 深度剔除 | 和透明搅在一起，深度与性能都难保证 |
| 透明后画，且常要远→近混合 | 顺序错会导致颜色花、遮挡错 |
| 天空、特效、最上层 Overlay 要夹在固定阶段 | 只能靠猜距离或写死特殊路径 |
| 美术想「水在叶子后、玻璃前」 | 没有可调的阶段编号，难以稳定控制 |

因此引擎用 **一个整数** 做统一的「阶段编号」：

- **大阶段之间**：严格按 queue 数值顺序  
- **阶段内部**：再走物体类型对应的排序 / 深度规则  

**功能概括：**

1. **定大阶段绘制顺序**（Background → Geometry → … → Overlay）  
2. **关联拨内排序策略**（≤2500 当不透明，≥2501 当透明）  
3. **给渲染管线挂钩**（哪些 Pass 画哪些 queue 范围）  
4. **允许材质级微调**（`Geometry+1`、`Transparent-1` 等），不必改引擎代码  

---

## 3. 官方命名队列（锚点，不是唯一合法值）

| 名称 | 默认索引 | 典型用途 |
|---|---|---|
| Background | 1000 | 背景、应最先画的内容 |
| Geometry | 2000 | 不透明几何（默认） |
| AlphaTest | 2450 | Alpha Test / 裁切（叶子等），放在实心几何之后更高效 |
| Transparent | 3000 | Alpha 混合（玻璃、粒子等，通常不按不透明那套写深度） |
| Overlay | 4000 | 最上层效果（如镜头光晕） |

说明：

- 这五个名字是 **官方约定锚点**，方便书写与沟通。  
- **不是写死只能用这五档**：可以 `Geometry+1`、`Transparent-1`，或直接写数字（如 `2001`、`2999`）。  
- 材质 queue 常用有效范围大约在 **0～5000**（见 `UnityEngine.Rendering.RenderQueue`）。

### 关键分界：2500

| 区间 | 含义 | 默认拨内排序 |
|---|---|---|
| **≤ 2500**（含 `GeometryLast = 2500`） | 按 **不透明** 处理 | 多由 `Camera.opaqueSortMode` 控制，默认近→远（利于 Early-Z） |
| **≥ 2501** | 按 **透明** 处理 | 多由 `Camera.transparencySortMode` / 工程透明排序设置控制，默认远→近 |

**天空盒特例：** 在所有不透明（queue ≤2500）画完之后、透明（≥2501）开始之前绘制。

---

## 4. 队列值是怎么确定的？Unity 固定死吗？

**没有固定死只能五档；有默认约定，可覆盖。**

确定顺序（从默认到覆盖）：

1. **Shader** SubShader 标签：`"Queue" = "Geometry"` / `"Transparent"` / `"Geometry+1"` 等  
2. **Material** Inspector 的 Render Queue，或脚本 `material.renderQueue`  
3. 运行时修改 `Material.renderQueue` 会立即影响该材质实例的绘制阶段  

示例（ShaderLab）：

```shaderlab
Tags { "Queue" = "Geometry" }
Tags { "Queue" = "Geometry+1" }    // 2001，仍偏不透明段
Tags { "Queue" = "Transparent-1" } // 2999，仍偏透明段
Tags { "Queue" = "3000" }
```

示例（脚本）：

```csharp
material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry + 1;
```

**实践建议：** 可以微调数值，但应落在语义正确的区间（不透明 ≤2500，透明 ≥2501）。仅为「想晚一点画」跨过 2500，会连同排序策略、阴影/深度相关行为一起改变，容易踩坑。

---

## 5. 单相机内：队列 + 物体类型，两层规则

同一相机、同一 Render Target 内，大致是：

```
先按 Render Queue（大阶段）
  → 再在阶段内按物体类型规则精排 / 深度测试
```

### 5.1 队列负责的「大顺序」

常见体感顺序：

**Background → Geometry → AlphaTest →（天空）→ Transparent → Overlay**

### 5.2 类型真正决定「谁挡住谁 / 谁叠在谁上」的规则

| 类型 | 阶段内主要规则 |
|---|---|
| 3D Mesh（不透明） | **深度缓冲（Z-Test / Z-Write）**。先画后画几乎不决定遮挡，近的挡住远的 |
| 3D 透明 / 粒子 | 一般按离相机距离 **从远到近** 画（可改 Transparency Sort Mode / Axis） |
| Sprite / Tilemap | **Sorting Layer → Order in Layer** → 材质 Render Queue → 距离（或 Transparency Sort Axis） |
| Screen Space - Camera / World Space Canvas | **Sorting Layer → Sort Order**，再才是距离 / Plane Distance |

要点：

- **Sorting Layer / Order in Layer 不是 Render Queue 的别名**，是 2D/UI 另一套排序键；物体最终仍会落到某个 `renderQueue`，参与「先画哪一大拨」。  
- 不透明物体即使 queue 略有先后，**最终遮挡仍以深度为准**（在正确写深度的前提下）。  
- 透明物体常常不写深度或深度行为不同，**绘制顺序对最终颜色影响很大**，因此才需要 Transparent 段 + 远→近。

---

## 6. 和「多相机 / 最终屏幕」的边界（避免混淆）

| 概念 | 管什么 |
|---|---|
| **Render Queue** | **同一台相机内部**，物体分阶段绘制顺序 |
| **Camera.depth（Built-in）/ Priority、Base·Overlay Stack（URP）** | **多台相机之间**谁先谁后；同目标时谁盖谁还看 Clear Flags（见《Unity-多相机绘制与叠画》） |
| **targetTexture / Display / SetTargetBuffers** | 相机画到哪块 Render Target（屏或 RT） |

最终屏幕上看到的内容：

- 来自所有 **输出目标为该 Display** 且未绑 RT 的相机（及其 Overlay），按相机顺序写入后缓冲的结果；  
- 绑了 RT 的相机 **不直接上屏**，需经 UI/材质采样后再被上屏链路画上去。  

**渲染队列不决定「最终屏幕是哪台相机的」**；它只在「某台相机已经开始画自己的那一帧」里起作用。

---

## 7. URP 中的补充说明

- URP **仍然使用 Render Queue** 参与物体排序与分阶段。  
- 同时还会看 Pass 的 **`LightMode`**（如 UniversalForward、ShadowCaster 等）决定进入哪些渲染步骤。  
- Queue 与 LightMode 不匹配时，可能出现警告、进错 Pass、阴影或深度表现异常。  
- 多 Base 相机：URP 通常先跑完所有输出到 RT 的 Base，再跑输出到 Screen 的 Base；同目标时 Priority 高的后画。  
- Overlay 相机：跟在某个 Base 的 Camera Stack 里，与该 Base **写同一目标**，不清颜色（深度可清），这是「相机级叠画」，与材质 Render Queue 是不同层级。

---

## 8. 怎么改、何时该改

| 手段 | 用途 |
|---|---|
| Shader `"Queue" = "..."` | 该类材质的默认阶段 |
| 材质 Render Queue / `material.renderQueue` | 单个材质微调（水、溶解、始终偏后的特效等） |
| 改 Sorting Layer / Order | 2D、Tilemap、部分 UI 的层内顺序（优先于纠结微小 queue） |
| 调 Camera Priority / Stack | 多相机叠加、小地图 RT 与主相机关系等 |

常见合法微调例子：

- `Geometry+1`：同为不透明，但比默认 Geometry 稍晚  
- `Transparent-1`：仍在透明段，但比默认 Transparent 稍早（如某些水面）  

---

## 9. 速查问答

**Q：渲染队列有哪些？是不是固定死的？**  
A：官方锚点是 Background(1000)、Geometry(2000)、AlphaTest(2450)、Transparent(3000)、Overlay(4000)。可以加减偏移或写自定义整数，不是只能五档；但 ≤2500 / ≥2501 会切换不透明与透明两套排序假设。

**Q：队列的作用是什么？**  
A：给单相机内的绘制提供「大阶段顺序」和「拨内排序策略分界」，并让管线/美术能稳定控制不透明、透明、特效的先后，而不靠物体距离硬猜。

**Q：和 Z-Test、Sorting Layer 谁说了算？**  
A：Queue 先定大拨；拨内不透明主要靠深度，透明靠距离排序，Sprite/UI 主要靠 Sorting Layer/Order。Queue 不能替代深度，也不能替代 2D 的 Sorting Layer。

**Q：多相机时队列怎么管最终画面？**  
A：不管。最终画面由「哪些相机写向同一 Display/RT」以及相机 Priority/Stack/Clear 决定；队列只作用于每台相机自己的那次绘制。

---

## 10. 记忆口诀

1. **队列 = 阶段编号，整数可调，五名是锚点**  
2. **2500 一分：前当不透明，后当透明**  
3. **先 Queue 分拨，再类型精排（Z / 距离 / Sorting Layer）**  
4. **Queue 管单相机内；多相机上屏另算**  
