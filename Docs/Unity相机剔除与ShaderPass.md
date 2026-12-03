# Unity 相机剔除与 Shader Pass

工程：Unity 2021.3 内置 Forward。SRP 规则相同，只是阶段名和 `LightMode` 字符串不同。

Pass 从相机步骤走到 Shader / SubShader 的完整说明见 [Unity-ShaderPass介绍](./Unity-ShaderPass介绍.md)。

---

## 1. 三层不要混

| 层 | 是什么 |
|---|---|
| 剔除列表 | 通过相机的 **Renderer**（外加 Light / Probe） |
| 绘制项 | 每个 Renderer 按 **SubMesh × 匹配到的 Pass** 展开后的一次提交 |
| DrawCall | 合批之后真正发给 GPU 的 `DrawIndexed` |

剔除按 Renderer 收；提交按 SubMesh × Pass 展开；GPU 按合批后的 DrawCall 执行。

「再画一次」发生在第二层：同一份网格索引，换一套 GPU 状态，再发一条绘制命令。不是复制 Renderer。

---

## 2. 发生在哪：`Camera.Render()`

「渲染阶段」不是 Shader 概念，而是 **`Camera.Render()` 里的一个步骤**。同一份剔除列表会被反复扫，每一步要的 `LightMode` 不同。

```
Camera.Render
├─ 取景              定矩阵/视锥，绑颜色+深度缓冲并 Clear，不画
├─ 剔除              产出 CullingResults，不画
├─ Depth Texture     按需；扫不透明 Renderer → ShadowCaster
├─ 阴影贴图          每盏投影灯扫一遍 → ShadowCaster
├─ Forward Opaque    Queue ≤ 2500；ForwardBase / Always，再 ForwardAdd × 灯
├─ Skybox            不走 Renderer 列表
├─ Forward Alpha     Queue ≥ 2501；光照 Pass 同 Opaque
├─ 后处理
└─（所有相机之后）Screen Space Overlay UI
```

会扫 Renderer、做 Pass 匹配的，只有深度、阴影、Opaque、Alpha。天空盒和后处理不走这份列表。

Opaque / Alpha 内部：不透明前到后，透明后到前；每个物体先 `ForwardBase`（主光+环境+光照贴图），再对每盏额外逐像素灯跑一次 `ForwardAdd`。所以这一个阶段里，一个物体就可能画 1+N 遍。

---

## 3. `CullingResults` 里有什么

结构很小：原生指针。数据只在当前渲染循环有效。

```
CullingResults
├── 可见 Renderer 列表     原生句柄，C# 不能 foreach
├── visibleLights
├── visibleOffscreenVertexLights   屏外但仍影响顶点的灯
├── visibleReflectionProbes
├── 每物体 灯/探针 索引表    Forward 填 unity_LightIndices
└── 阴影矩阵 / 包围盒查询
```

公开数组是灯和探针。物体在内部 Renderer 索引里（带包围盒、Layer、距离、阴影标志），只能整份交给 `DrawRenderers`。

元素是 **Renderer 组件**（`MeshRenderer`、`SkinnedMeshRenderer` 等），不是 GameObject。剔除按世界 AABB；`OnBecameVisible` 也挂在这个粒度上。

---

## 4. Pass 是什么，怎么匹配到阶段

结构：`Shader → SubShader（选一套兼容实现）→ Pass`。

Pass = 一次完整的 GPU 绘制配方：VS/PS + 渲染状态（ZWrite、Cull、Blend…）。挂到哪个阶段，靠标签，不靠书写顺序：

```shaderlab
Tags { "LightMode" = "ShadowCaster" }
```

没写则内置当成 `Always`，URP 当成 `SRPDefaultUnlit`。`#pragma surface` 会自动拆出 `ForwardBase` / `ForwardAdd` / `ShadowCaster`。

匹配流程：先按 LOD/平台选定一个 SubShader（没有则 Fallback）→ 当前阶段拿出要找的 LightMode → 在该 SubShader 里做**字符串相等**。对上就画，对不上就跳过，不借用别的 Pass。同名有多个则按书写顺序全画。Queue/Layer 只筛 Renderer，不参与 Pass 匹配。变体（`shader_feature`）是 Pass 定了之后的事。

内置 Forward 常见对应：

- 阴影 / Depth Texture → `ShadowCaster`
- 主着色 → `ForwardBase`（或无标签的 `Always`）
- 额外逐像素灯 → `ForwardAdd`，一盏一遍
- 烘焙 → `Meta`，不进游戏相机

既没有 `ForwardBase` 也没有 `ForwardAdd` 时，改走 Vertex Lit（`Vertex` / `VertexLM`）。SRP 则是 `DrawingSettings` 里列出要找的 `ShaderTagId`，配到的都画。

---

## 5. 「再画一次」

不是复制物体，是：**同一 SubMesh 的 VB/IB，SetPass 到另一套程序和状态，再 `DrawIndexed` 一次。**

```
SetPass(passIndex)      绑该 Pass 的 shader + 渲染状态
绑 VB / IB / 常量
DrawIndexed(submesh)
```

GPU 两次都完整走：顶点 → 光栅化 → 片元 → 输出合并。第二次写到该 Pass 绑定的目标（阴影图、深度 RT、相机颜色缓冲）。

一次 Draw 没法同时满足「灯光空间只写深度」和「相机里做光照」，所以要分 Pass。两种「再画」：

- **跨阶段（更常见）**：Shadow 一遍，Forward 再一遍
- **同阶段内**：多 Pass 特效，或 `ForwardAdd` × 灯

Frame Debugger 里都是两条独立 Draw。不同 Pass 状态不同，一般合不到一次；Profiler 里更贵的往往是 **SetPass**，不是多一次同状态的 Draw。

---

## 6. 多 SubMesh × 多 Pass

来源不同：

- **SubMesh**：网格怎么切材质槽。`materials[i]` 对应 SubMesh i 的一段三角形索引。一块模型要金属+玻璃+橡胶，DCC 就会导出多个槽。GPU 没有「一块网格多种材质」，Unity 用多次绑不同 Material 再 Draw 实现。单材质通常就 1 个 SubMesh。
- **Pass**：在 Material/Shader 上，不在 SubMesh 上。SubMesh 只回答「画哪段三角形」；Shader 回答「这一阶段用哪套程序」。

```
1 Renderer
  └─ Mesh
       ├─ SubMesh0 + materials[0]  → 本帧各阶段匹配到的 Pass 各画 1 次
       └─ SubMesh1 + materials[1]  → 同上
```

合批前：`Draw 次数 ≈ Σ（每个 SubMesh 在各阶段匹配到的 Pass 数）`。

例如 1 个 Renderer、2 个 SubMesh、Standard、再加 2 盏逐像素灯：

`2×ShadowCaster + 2×ForwardBase + 2×ForwardAdd×2灯 = 8`（合批前）。剔除列表里仍是 1 个 Renderer。
