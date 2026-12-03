# Unity Shader Pass 功能介绍

> 适用范围：本工程 **Unity 2021.3 内置 Forward**（`GraphicsSettings` 未挂自定义管线）。  
> SRP（URP/HDRP）规则相同，只是阶段名和 `LightMode` 字符串不同，见文末对照。  
> 相关文档：[相机剔除与 Shader Pass](./Unity相机剔除与ShaderPass.md)、[渲染队列](./Unity-渲染队列说明.md)、[多相机绘制与叠画](./Unity-多相机绘制与叠画.md)

本文按一次相机绘制的真实顺序讲：先走进 `Camera.Render()` 的某一步，这一步带着要找的 `LightMode`，再落到物体的 Shader → SubShader → Pass。

---

## 1. 一句话定义

**Pass 是 Shader 里一次完整的 GPU 绘制配方**：顶点/片元程序，加上这一次绘制要用的渲染状态（深度、剔除、混合、模板等）。

引擎在某个渲染步骤需要画这个物体时，把这份配方绑上去，对同一份网格再发一次 `DrawIndexed`。没有匹配到的 Pass，这一步就不画这个物体。

方向永远是：

```
管线当前步骤  ──带着要找的 LightMode──▶  Shader / SubShader 里找同名 Pass
```

不是 Shader 先报一个 LightMode，再由管线决定去哪画。

---

## 2. 先分清三层名字

这三层经常被都叫做「Pass」，不要混：

| 层 | 是什么 | 谁定的 |
|---|---|---|
| **引擎步骤 / 渲染阶段** | `Camera.Render()` 里的 Depth、阴影、Opaque、Alpha | 管线写死（Built-in）或 C# Renderer Feature（SRP） |
| **Render Queue** | 材质上的整数，筛「进不进这一步、进了排第几」 | Shader 标签 / Material.renderQueue |
| **Shader Pass** | 这一步真正绑到 GPU 上的程序 + 状态 | Shader 文本里的 `Pass { ... }` |

另有三层提交粒度也不要混：

| 层 | 是什么 |
|---|---|
| 剔除列表 | 通过相机的 **Renderer**（外加 Light / Probe） |
| 绘制项 | 每个 Renderer 按 **SubMesh × 匹配到的 Pass** 展开后的一次提交 |
| DrawCall | 合批之后真正发给 GPU 的 `DrawIndexed` |

「再画一次」发生在绘制项这一层：同一份网格索引，换一套 GPU 状态，再发一条绘制命令。不是复制 Renderer。

---

## 3. 相机渲染的基本流程

一次游戏相机绘制从 `Camera.Render()` 开始。先取景（定矩阵、绑目标缓冲），再剔除，再按固定顺序走进若干绘制步骤。同一份剔除列表会被后面几步反复扫，每一步要的 `LightMode` 不同。

```
一帧
│
├─ 每台相机各自跑完一整套 Camera.Render()
│    │
│    ├─ 0. 取景                         还不画三角形
│    │     View / Projection（以及后面的 MVP）
│    │     视锥体 6 个裁剪面
│    │     绑这一相机的目标：颜色缓冲 + 深度缓冲（可含 HDR、MSAA）
│    │     Culling Mask、近远平面、Viewport、Clear Flags
│    │     按 Clear Flags 清空这对缓冲（内容仍是清空后的底，不是场景）
│    │
│    ├─ 1. 剔除                         产出 CullingResults，不画、不匹配 Pass
│    │
│    ├─ 2. Depth Texture（按需）         扫不透明 Renderer，要找 ShadowCaster
│    ├─ 3. 阴影贴图（每盏投影灯一遍）     扫投影物体，要找 ShadowCaster
│    │
│    ├─ 4. Forward Opaque               Queue ≤ 2500 的物体
│    │     ├─ 4a. 先扫一遍               要找 ForwardBase（或 Always）
│    │     └─ 4b. 每盏额外逐像素灯再扫    要找 ForwardAdd
│    │
│    ├─ 5. Skybox                       不扫 Renderer 列表，不匹配 Pass
│    │
│    ├─ 6. Forward Alpha                Queue ≥ 2501 的物体
│    │     按 Queue 排：Transparent(3000) → Overlay(4000)
│    │     Screen Space-Camera / World Space UI 也多半在这一段
│    │     ├─ 6a. 先扫一遍               要找 ForwardBase（或 Always）
│    │     └─ 6b. 每盏额外逐像素灯再扫    要找 ForwardAdd
│    │
│    └─ 7. 后处理                       本相机场景已经画完
│                                       不扫 Renderer，不匹配物体 LightMode
│                                       对「整张已画好的图」做全屏绘制
│                                       Queue Overlay、Camera 模式 UI 会被后处理吃到
│
└─ Screen Space Overlay UI              所有相机都结束之后才画
     不进任何 Camera.Render()，后处理吃不到
     盖在最终后缓冲最上面
```

真正会「拿出 LightMode 去对 Pass」的，只有 **2、3、4、6**。天空盒和后处理不走这份 Renderer 列表。烘焙器另找 `Meta`，不进游戏相机。

**后处理的位置：** 默认在 **Forward Alpha 之后、本相机结束之前**。它吃的是这台相机已经写好的颜色（以及深度图），不是再按物体找 Pass。少数效果（如 SSAO）会插在不透明之后、透明之前（`BeforeImageEffectsOpaque`），仍不扫物体列表。Built-in 入口是 `OnRenderImage` / 后处理组件；CommandBuffer 对应 `BeforeImageEffects` / `AfterImageEffects`。

**两处都叫 Overlay，不是同一步：**

| 名字 | 在哪 | 后处理吃不吃得到 |
|---|---|---|
| 材质 Queue `Overlay`(4000) | `Camera.Render()` 的 Forward Alpha 末尾 | 吃得到 |
| Canvas **Screen Space - Camera** | 多半随该相机的 Alpha/Overlay 段 | 吃得到 |
| Canvas **Screen Space - Overlay** | 所有相机的 `Camera.Render()` **之外、之后** | 吃不到 |

`CullingResults` 里是可见 Renderer、灯、探针，**没有 LightMode**。剔除只回答「这台相机能看见谁」。LightMode 是后面某一步自己带着的参数。

### 3.1 「当前步骤」指哪一步

不是全局变量，是函数按顺序执行到哪一段「扫可见物体、按某个 LightMode 去画」的代码。

- 跑到阴影这段 → 这段代码写死了找 `"ShadowCaster"`
- 跑到不透明主着色 → 这段代码写死了找 `"ForwardBase"`
- 还在不透明阶段，但开始加灯 → 这段代码写死了找 `"ForwardAdd"`

Shader 不会收到「你现在处于第几步」这种通知。引擎只是拿着这个字符串，去选中的 SubShader 里做全等匹配。

Built-in 这张表在原生代码里，C# 看不到、也改不了。SRP 则写在 `DrawingSettings` 的 `ShaderTagId` 里。

### 3.2 这些步骤和 Queue 排序谁先谁后

**管线步骤在外，Queue 在内。** Queue 不是和 Depth / 阴影 / Opaque 并列的另一步。

走进某一步之后，这一步才用 Queue 做两件事：

1. **筛**：谁能进这一轮（Opaque 只要 ≤2500，Alpha 只要 ≥2501）
2. **排**：进了之后谁先画（先按 Queue 从小到大，再按距离 / 材质等精排）

```
已处于某一步（例如 Forward Opaque）
  → Queue 判定它属于这一步，并排好它在列表里的位置
  → 才拿这一步的 LightMode 去对 Pass
```

主颜色缓冲上肉眼顺序是：

**Background(1000) → Geometry(2000) → AlphaTest(2450) → 天空 → Transparent(3000) → Overlay(4000)**

这是因为 Built-in 把 Queue 在 **2500** 切开，分别塞进两个已经排好的步骤：Opaque 永远早于 Alpha；Opaque 里面 2000 永远早于 2450。Depth / 阴影更早，不把 1000～4000 全部排一遍。

Queue、Layer 只筛 Renderer、定顺序，**不参与 LightMode 字符串匹配**。

### 3.3 Depth Texture 和阴影贴图在处理什么

这两步都是 **先只写深度、不给场景上色**，给后面的着色当查询表。本身都不往相机颜色缓冲上色。

| 图 | 渲染时回答的问题 | 谁在用 |
|---|---|---|
| Depth Texture | 屏幕这个像素后面，最近的不透明表面离相机有多远？ | 软粒子、雾、SSAO、景深、从深度还原世界坐标 |
| 阴影贴图 | 这一点到灯的路上，有没有更近的遮挡物？ | ForwardBase / ForwardAdd 算光照时决定亮还是暗 |

都常匹配 `ShadowCaster`，但 **观察点、写出目标和消费者都不同**，所以不能合成一步。

| | Depth Texture（相机深度图） | 阴影贴图 |
|---|---|---|
| 站在哪看 | **这台相机** | **这盏投影灯**（方向光还有级联，等于好几份） |
| 写出到哪 | `_CameraDepthTexture`，每台相机通常一张 | 每盏投影灯一张（或一组）阴影图 |
| 每个像素记什么 | 离相机最近的不透明表面有多远 | 离这盏灯最近的遮挡表面有多远 |
| 谁来用 | 软粒子、雾、SSAO、景深、从深度还原世界坐标 | ForwardBase / ForwardAdd **算光照时**采样，判断这一点被不被挡住 |
| 为何必须在 Opaque 之前 | 透明、软粒子、部分效果画的时候就要采样场景深度 | 主着色算阴影时，阴影图必须已经存在 |

**Depth Texture 处理的是「从相机看，场景几何有多深」。**  
后面有人问「屏幕这个像素后面的世界点有多远」时，去采样这张图。它不是给物体上色用的，也不是阴影本身。相机没开 `depthTextureMode`、也没有需要深度的效果时，这一步可以不做。

**阴影贴图处理的是「从灯看，最近的遮挡物有多远」。**  
主着色时把像素变到灯光空间，和阴影图里记下的深度比：比图上更远，就是在阴影里。一盏投影灯扫一遍；多盏灯、方向光多级联，就会画多次。没开阴影的灯不走这一步。

二者都要单独提前画，是因为一次绘制只能绑一套观察投影矩阵、写到一块目标：

- 主着色必须用 **相机** 矩阵，才能把物体画到屏幕正确位置
- 阴影比较必须用 **灯光** 矩阵，才能知道灯看过去谁挡住谁
- 深度图必须能当 **纹理被采样**；正在写入的那块深度缓冲，同一趟里通常不能当纹理再用

所以引擎先用 `ShadowCaster` 从相机画一张可采样的深度图，再从每盏灯画阴影图，最后才进入 Forward，用相机矩阵上色，并采样前面准备好的图。同一套 Pass，换的是矩阵和渲染目标，不是少跑顶点/着色阶段。

### 3.4 和「相机颜色缓冲 + 深度缓冲」的关系

那段「取景产出颜色 + 深度缓冲」说的是主流程里的 **第 0 步：取景**，在剔除之前。这里的「产出」是指 **指定并绑定这对目标**（画到哪、清不清理），不是场景已经画进去了。

| 你那段话里的产出 | 落在主流程哪一步 | 此时缓冲里有什么 |
|---|---|---|
| View、Projection、MVP、视锥 6 面 | **0. 取景** | 还没有三角形 |
| 目标缓冲：颜色 + 深度（HDR、MSAA） | **0. 取景** 绑上，并按 Clear Flags 清空 | 清空后的底色 / 清空后的深度，不是场景 |
| 即将参加剔除的层和距离 | **0. 取景** 定好，**1. 剔除** 才用 | 仍无场景像素 |
| 真正的场景颜色 | **4. Opaque → 5. 天空 → 6. Alpha → 7. 后处理** 写入这对颜色缓冲 | 逐渐填满 |
| 真正的场景深度（硬件 Z） | 主要是 **4. Opaque** 的 ZWrite 写入这对深度缓冲 | 不透明遮挡关系 |

取景 + 剔除 **不会** 填好场景颜色和深度。剔除只产出 `CullingResults`（可见物体和灯）。颜色缓冲、深度缓冲是这台相机绑定的**绘制目标**，真正的场景内容是后面各步一点点写进去的。

一共三份不要混：

```
取景 + 剔除
  └─ 只有可见列表，缓冲还是空的（或刚被 Clear）

相机绑定的目标（最终要出的那张图）
  ├─ 颜色缓冲     Forward Opaque / Skybox / Alpha / 后处理 写颜色
  └─ 深度缓冲     同一趟绘制里 ZWrite 写的硬件深度，供 ZTest 挡后面的物体
                  一般不能当纹理给 Shader 采样

旁路数据（给 Shader 采样用，不是那对「屏幕缓冲」本身）
  ├─ Depth Texture    相机视角的可采样深度，内容接近上面那份深度缓冲的不透明部分
  └─ 阴影贴图         灯光视角的可采样深度，和相机那一对无关
```

| 资源 | 谁写 | 和相机那对缓冲的关系 |
|---|---|---|
| 颜色缓冲 | Opaque / 天空 / Alpha / 后处理 | **就是**相机要出的图 |
| 深度缓冲 | 主要是 Opaque 的 `ZWrite On` | **就是**这张图配套的硬件深度，用来做遮挡测试 |
| Depth Texture | Depth Texture 那一步（或从不透明之后的深度缓冲拷出来） | **另一份**可采样拷贝/预渲染；数值上像相机深度，但不是同一块显存 |
| 阴影贴图 | 阴影那一步 | **无关**。灯的深度，不写入相机颜色/深度 |

关联可以记成：

1. **深度缓冲** 是「画相机那张图时随身带着的尺子」，边画边做遮挡。  
2. **Depth Texture** 是把「相机看到的深度」做成一张可以采样的图。内容来自同一批不透明物体、同一个相机视角，所以和深度缓冲高度相似；存在的原因是深度缓冲正在被绑定写入，Shader 通常不能同时采样它。软粒子、SSAO 采样的是 Depth Texture，不是那块硬件深度。  
3. **颜色缓冲** 是 Forward 真正上色的地方。上色时会 **读取** Depth Texture / 阴影贴图，**写入** 颜色缓冲，并继续 **读写** 深度缓冲做 ZTest/ZWrite。  
4. **阴影贴图** 既不是颜色，也不是相机深度。它不参与相机的遮挡测试，只在着色阶段被采样。

时间线上对这四块的操作：

```
0. 取景               绑上相机的颜色缓冲 + 深度缓冲，按 Clear Flags 清空
1. 剔除               四块都还没填场景内容
2. Depth Texture      写 Depth Texture（不写相机那对颜色/深度）
3. 阴影贴图           写各灯的阴影图（不写相机那对颜色/深度）
4. Forward Opaque     第一次往取景绑的那对缓冲里画场景：写颜色 + 写深度
5–6. Skybox / Alpha   继续写这张颜色；透明多半不写深度
7. 后处理             读这张颜色（和 Depth Texture），再写回这张颜色
```

Depth Texture、阴影贴图写的是**另外的**目标，不是取景时绑的那对「颜色 + 深度」。取景指定的那一对，要等到 Opaque 才开始出现场景。

所以：Depth Texture / 阴影贴图 **不是**「剔除之后得到的颜色+深度」；相机的颜色+深度 **也不是** 剔除的产物，而是 Opaque 起才开始填的绘制目标。前两步是为填这对本缓冲准备采样数据。

---

## 4. 当前步骤要找的 LightMode 从哪来

从 **管线当前步骤自己** 来，不是从 Shader、材质或 `CullingResults` 里读出来的。

Built-in Forward 对照：

| 引擎步骤 | 要找的 LightMode | 写到哪 |
|---|---|---|
| Depth Texture | `ShadowCaster` | 相机深度图 |
| 阴影贴图 | `ShadowCaster` | 灯光空间阴影图 |
| Forward Opaque / Alpha 主着色 | `ForwardBase`（没写标签则当 `Always`） | 相机颜色缓冲 |
| 上述阶段的额外逐像素灯 | `ForwardAdd`（一盏一遍） | 相机颜色缓冲（叠加） |
| 没有 ForwardBase 也没有 ForwardAdd | 改走 `Vertex` / `VertexLM` | 相机颜色缓冲 |
| 光照烘焙（非游戏相机） | `Meta` | 烘焙数据 |

没写 `LightMode` 的 Pass，内置当成 `"Always"`。主着色阶段会把它一起画；阴影步骤要的是 `"ShadowCaster"`，对不上就不会进阴影。

例外（仍然是调用方先定名字，再去 Shader 里匹配）：

| 来源 | 找什么 |
|---|---|
| `Camera.SetReplacementShader` / `RenderWithShader` | 你指定的替换标签（常用 `RenderType`，不是 `LightMode`） |
| `CommandBuffer.DrawRenderer`、`Graphics.DrawMesh` | 你指定的 pass 名或索引 |
| 光照烘焙 | 烘焙器找 `"Meta"` |

---

## 5. 落到 Shader → SubShader → Pass

物体能画，是因为 Renderer 上挂了 Material，Material 引用了 Shader。匹配发生在 **已经选中的那一个 SubShader** 里，不是整个 Shader 文件全文搜索。

```
Shader "My/Lit"
  ├─ Properties          材质面板上的参数，不参与 Pass 匹配
  ├─ SubShader           按 LOD / 平台选一套，只用其中一个
  │    ├─ Tags           Queue、RenderType 等（SubShader 级）
  │    ├─ Pass { ... }   真正的一次绘制配方
  │    ├─ Pass { ... }
  │    └─ Pass { ... }
  ├─ SubShader           更低配的备选实现
  └─ Fallback            所有 SubShader 都不支持时换另一个 Shader
```

### 5.1 先选 Shader

Renderer 的某个材质槽 → `Material.shader`。一个 Renderer 有几个 SubMesh，通常就有几个材质槽：`materials[i]` 对应 SubMesh i。

### 5.2 再选一个 SubShader

按 LOD、图形 API、硬件能力，从上到下找第一个能跑的 SubShader。选中之后，后面所有 Pass 匹配都只在这一套里进行。全部不支持则走 `Fallback`。

多个 SubShader 不是「每个都画一遍」，而是「选一套兼容实现」。

### 5.3 最后在这个 SubShader 里找 Pass

Pass 是真正发给 GPU 的那一次绘制，结构大致是：

```shaderlab
Pass {
    Name "FORWARD"                              // 给 UsePass 引用，不参与管线匹配
    Tags { "LightMode" = "ForwardBase" }        // 给管线匹配

    Cull Back                                   // 渲染状态
    ZWrite On
    ZTest LEqual
    Blend One Zero

    CGPROGRAM
    #pragma vertex vert
    #pragma fragment frag
    #pragma multi_compile_fwdbase               // 变体：Pass 定了之后才选
    // ...
    ENDCG
}
```

一个 Pass 通常有两类内容：

1. **程序**：顶点着色器 / 片元着色器（以及可选的几何着色器等）
2. **状态**：`Cull`、`ZWrite`、`ZTest`、`Blend`、`Offset`、`ColorMask`、Stencil 等

`Name` 和 `LightMode` 职责不同：

| 标签 | 给谁用 |
|---|---|
| `Name "FORWARD"` | `UsePass "My/Lit/FORWARD"` 引用 |
| `Tags { "LightMode" = "ForwardBase" }` | 管线当前步骤拿来做字符串全等 |

`#pragma surface` 会自动拆出 `ForwardBase` / `ForwardAdd` / `ShadowCaster`，不必手写三份，但运行时仍然是三个独立 Pass。

其它 Pass 形态：

| 写法 | 作用 |
|---|---|
| 普通 `Pass { }` | 本文件里的一次绘制配方 |
| `UsePass "ShaderName/PASSNAME"` | 复用别的 Shader 里已命名的 Pass |
| `GrabPass { }` | 先把当前屏幕拷进一张图，供后面的 Pass 采样 |

---

## 6. 匹配规则

对每个可见 Renderer、当前这一轮扫描：

1. 按 LOD / 平台选定一个 SubShader（没有则 Fallback）
2. 拿出 **这一步要找的字符串**，例如 `"ShadowCaster"`
3. 在该 SubShader 里对每个 Pass 的 `LightMode` 做 **字符串全等**
4. 对上就 `SetPass` 再画；对不上就跳过，**不借用**别的 Pass
5. 同名有多个，按书写顺序全画
6. 变体（`shader_feature` / `multi_compile`）是 Pass 定了之后，再按关键字选一条变体

对不上的典型后果：物体能出现在 Forward 里，但没有阴影；或阴影有、主着色没有——往往是缺了对应 `LightMode` 的 Pass，而不是 Queue 写错。

---

## 7. 匹配成功之后：SetPass 再画

不是复制物体，是 **同一 SubMesh 的 VB/IB，换成另一套程序和状态，再 `DrawIndexed` 一次**：

```
SetPass(passIndex)      绑该 Pass 的 shader + 渲染状态
绑 VB / IB / 常量
DrawIndexed(submesh)
```

一次 Draw 没法同时满足「灯光空间只写深度」和「相机里做光照」，所以要分 Pass。两种「再画」：

- **跨步骤（更常见）**：阴影步骤一遍 `ShadowCaster`，Forward 步骤再一遍 `ForwardBase`
- **同步骤内**：多 Pass 特效，或 `ForwardAdd` × 灯

Frame Debugger 里都是两条独立 Draw。不同 Pass 状态不同，一般合不到一次；Profiler 里更贵的往往是 **SetPass**，不是多一次同状态的 Draw。

### 7.1 Pass 送进 GPU 之后：内部永远是同一条流水线

`Camera.Render()` 的 Depth / 阴影 / Opaque / Alpha 是 **CPU 侧引擎步骤**。顶点阶段、着色（片元）阶段 **不是其中的另一步**，而是每一次 `DrawIndexed` 进入 GPU 后都要走完的固定流水线。

嵌套关系：

```
Camera.Render()                         CPU：外层时间线
  └─ 某一个引擎步骤（Depth / 阴影 / Opaque / Alpha …）
       └─ 筛 Queue、排序、按 LightMode 匹配到某个 Pass
            └─ SetPass + DrawIndexed     CPU 把配方交给 GPU
                 └─ GPU 内部（每次 Draw 都完整走一遍）：
                      输入装配                按索引取出顶点
                      → 顶点阶段              #pragma vertex，模型空间→裁剪空间
                      →（可选 曲面细分 / 几何着色器）
                      → 光栅化                三角形变成像素，插值，可做 Early-Z
                      → 着色阶段              #pragma fragment，逐像素采样/光照
                      → 输出合并              深度测试/写入、混合、颜色掩码 → 写出到目标
```

对应到 Shader 文本：

| GPU 阶段 | Shader 里是什么 | 干什么 |
|---|---|---|
| 输入装配 | 网格的 VB / IB，不写在 Pass 里 | 按索引取出顶点 |
| **顶点阶段** | `#pragma vertex vert` | 模型空间 → 裁剪空间，算 UV、法线、光照插值量 |
| 光栅化 | 固定功能（可被 Cull / ZTest 等状态影响） | 三角形覆盖哪些像素；深度可在此做 Early-Z |
| **着色阶段** | `#pragma fragment frag` | 每个像素采样、光照、裁切；输出颜色（和可选深度） |
| 输出合并 | Pass 上的 `ZWrite` / `ZTest` / `Blend` / `ColorMask` | 和当前 RT 里已有的深度、颜色合并 |

「所谓匹配 Pass 去画」展开后就是上面这一整条。换引擎步骤，换的是 **哪套顶点/着色程序、绑哪块渲染目标、什么渲染状态**；GPU 阶段顺序不变。

剔除步骤没有 Draw，所以 **没有** 顶点阶段和着色阶段。

### 7.2 套进 Camera.Render()：每次「去画」里面才有顶点阶段和着色阶段

```
一帧
│
├─ Camera.Render()                      ← 每台相机一整套；外层时间线写死（CPU）
│    │
│    ├─ 取景                             还不画三角形
│    │    算出 View / Projection、视锥
│    │    绑上这一相机的目标：颜色缓冲 + 深度缓冲
│    │    按 Clear Flags 清空（底色/空深度，不是场景）
│    │    ✗ 没有顶点阶段，也没有着色阶段
│    │
│    ├─ 剔除                             按包围盒，还不按 Queue 排序
│    │    只在 CPU 上做，无绘制
│    │    ✗ 没有顶点阶段，也没有着色阶段
│    │
│    ├─ Depth Texture
│    │    已进入「深度」这一步
│    │    → 再筛物体（基本是不透明）
│    │    → 匹配 LightMode = ShadowCaster → 对应 Pass
│    │    → SetPass + DrawIndexed
│    │         GPU：输入装配
│    │              → 顶点阶段（物体→相机裁剪空间）
│    │              → 光栅化
│    │              → 着色阶段（多为裁切 / 空，常不写颜色）
│    │              → 输出合并，写到相机深度图
│    │
│    ├─ 阴影贴图
│    │    已进入「阴影」这一步
│    │    → 再筛投影物体
│    │    → 匹配 LightMode = ShadowCaster → 同一类 Pass（常量换成灯光矩阵）
│    │    → SetPass + DrawIndexed
│    │         GPU：输入装配
│    │              → 顶点阶段（物体→灯光裁剪空间）
│    │              → 光栅化
│    │              → 着色阶段（同样偏深度，可做透明度裁切）
│    │              → 输出合并，写到该灯的阴影图
│    │
│    ├─ Forward Opaque                   ← 先到这一步
│    │    → 筛 Queue ≤ 2500
│    │    → 按 Queue 从小到大排
│    │    → 同 Queue 内再按距离 / 材质等
│    │    → 匹配 LightMode 去画
│    │         ├─ ForwardBase
│    │         │    GPU：输入装配
│    │         │         → 顶点阶段（物体→相机裁剪空间，带光照插值）
│    │         │         → 光栅化（不透明，利于提前深度剔除）
│    │         │         → 着色阶段（主光+环境+光照贴图+采样阴影图）
│    │         │         → 输出合并，写到相机颜色缓冲（并写深度）
│    │         └─ ForwardAdd × 每盏额外逐像素灯
│    │              GPU：输入装配
│    │                   → 顶点阶段（仍在相机空间，这盏灯的数据）
│    │                   → 光栅化
│    │                   → 着色阶段（只算这一盏灯）
│    │                   → 输出合并，叠加到颜色缓冲（常不写深度）
│    │
│    ├─ Skybox                           插在不透明和透明之间，不看 Queue
│    │    不扫 Renderer 列表，但天空盒自己仍是一次绘制
│    │    GPU：输入装配 → 顶点阶段 → 光栅化 → 着色阶段 → 输出合并写颜色（通常不写深度）
│    │
│    ├─ Forward Alpha                    ← 先到这一步
│    │    → 筛 Queue ≥ 2501
│    │    → 按 Queue 从小到大排（3000 透明在前，4000 Overlay 在后）
│    │    → 同 Queue 内再按远→近 / Canvas Sort Order 等
│    │    → 匹配 LightMode 去画（同样 ForwardBase，再 ForwardAdd × 灯）
│    │         ├─ Transparent(3000) 等
│    │         │    GPU：输入装配
│    │         │         → 顶点阶段（相机裁剪空间）
│    │         │         → 光栅化
│    │         │         → 着色阶段（透明光照 / 纹理）
│    │         │         → 输出合并，按混合叠到颜色缓冲（常不写深度）
│    │         ├─ Queue Overlay(4000)    材质队列 Overlay（光晕等），仍是物体 Pass
│    │         │    GPU：同上一条流水线，只是更晚画、常始终盖在透明之上
│    │         └─ Screen Space-Camera / World Space UI
│    │              跟这台相机走，多半也在这一段
│    │              GPU：输入装配（UI 网格）
│    │                   → 顶点阶段（变到该相机裁剪空间）
│    │                   → 光栅化
│    │                   → 着色阶段（UI / 字体材质）
│    │                   → 输出合并，混合到这台相机的颜色缓冲
│    │
│    └─ 后处理                           ← 本相机场景 + Queue Overlay + Camera UI 已经画完
│         不筛 Queue，不匹配物体 LightMode
│         输入：这台相机已经画好的颜色图（以及深度图）
│         GPU：全屏三角形/四边形
│              → 顶点阶段（几乎只做裁剪空间透传）
│              → 光栅化（铺满屏幕）
│              → 着色阶段（Bloom、调色、抗锯齿等，采样那张已画好的图）
│              → 输出合并，写回相机目标（或再交下一条后处理）
│
└─ Screen Space Overlay UI              ← 所有相机的 Camera.Render() 都结束之后
     不进剔除列表，不匹配场景 LightMode，后处理吃不到
     GPU：输入装配（Canvas 合批后的 UI 网格）
          → 顶点阶段（正交投射到屏幕）
          → 光栅化
          → 着色阶段（UI / 字体材质）
          → 输出合并，盖到最终后缓冲最上面
```

读这张表时抓住两点：

1. **顶点阶段 / 着色阶段出现的位置**：只出现在箭头「匹配 Pass → SetPass → 绘制」之后，作为 GPU 内部阶段。
2. **各引擎步骤的差别**：主要在顶点阶段用哪套变换、着色阶段算不算光照、输出合并写深度还是写颜色。不是「深度步骤只有顶点、Forward 才有着色」。

### 7.3 各引擎步骤里，顶点阶段和着色阶段各干什么

| 引擎步骤 | 顶点阶段 | 着色阶段 | 输出合并 |
|---|---|---|---|
| 剔除 | 无 | 无 | 无 |
| Depth Texture | 变到 **相机** 裁剪空间 | 几乎不着色，或做镂空裁切 | 只写 **相机深度图** |
| 阴影贴图 | 变到 **灯光** 裁剪空间 | 同上，偏深度 | 只写 **阴影图** |
| Opaque ForwardBase | 变到相机裁剪空间，准备光照插值 | 主光、环境、贴图、采样阴影 | 写 **颜色 + 深度** |
| Opaque ForwardAdd | 仍在相机空间，换一盏灯的数据 | 只算这一盏灯 | **叠加**颜色，多半不写深度 |
| Skybox | 天空盒网格自己的顶点变换 | 采样天空 | 写颜色 |
| Alpha ForwardBase / Add | 与不透明同类的顶点变换 | 透明着色 | **混合**颜色，多半不写深度 |
| Queue Overlay(4000) | 与 Alpha 同类，只是更晚画 | 光晕等最上层物体着色 | 混到**本相机**颜色缓冲 |
| Screen Space-Camera UI | 变到该相机裁剪空间 | UI / 字体 | 混到**本相机**颜色缓冲（后处理吃得到） |
| 后处理 | 全屏网格透传到裁剪空间 | 采样已画好的颜色/深度，做滤镜 | 写回相机目标 |
| Screen Space Overlay UI | 正交投射到屏幕 | UI / 字体 | 盖到**最终后缓冲**（所有相机之后） |

同一个 `ShadowCaster` Pass 会在深度和阴影里各跑一遍完整的「顶点阶段 → 着色阶段」。差别是引擎绑的观察投影矩阵和渲染目标不同：一次当相机深度用，一次当灯光深度用。

Forward 的「着色」发生在 **片元着色器** 里（逐像素光照）。顶点着色器也可以做逐顶点光照（`Vertex` / `VertexLM` 路径），那是另一套 Pass，不是 Depth 步骤。

---

## 8. SubMesh 和 Pass 怎么相乘

来源不同：

- **SubMesh**：网格怎么切材质槽。`materials[i]` 对应 SubMesh i 的一段三角形索引。GPU 没有「一块网格多种材质」，Unity 用多次绑不同 Material 再 Draw 实现。
- **Pass**：在 Material/Shader 上，不在 SubMesh 上。SubMesh 只回答「画哪段三角形」；Shader 回答「这一阶段用哪套程序」。

```
1 Renderer
  └─ Mesh
       ├─ SubMesh0 + materials[0]  → 本帧各步骤匹配到的 Pass 各画 1 次
       └─ SubMesh1 + materials[1]  → 同上
```

合批前：

```
Draw 次数 ≈ Σ（每个 SubMesh 在各步骤匹配到的 Pass 数）
```

例如 1 个 Renderer、2 个 SubMesh、Standard、再加 2 盏逐像素灯：

`2×ShadowCaster + 2×ForwardBase + 2×ForwardAdd×2灯 = 8`（合批前）。剔除列表里仍是 1 个 Renderer。

---

## 9. 整条链路串起来（一个物体）

假设场景里有一个不透明 MeshRenderer，材质是 Standard，本帧还有 1 盏主方向光 + 2 盏逐像素点光，相机开了深度图和阴影。

```
Camera.Render
│
├─ 剔除
│    这个 Renderer 的 AABB 在视锥里 → 进入 CullingResults
│
├─ Depth Texture                    当前要找 "ShadowCaster"
│    Queue ≤ 2500，过筛
│    选中 Shader 的某个 SubShader
│    找到 ShadowCaster Pass → SetPass → 绘制
│         顶点阶段（相机空间）→ 光栅化 → 着色阶段（几乎不着色）→ 输出合并写深度图
│
├─ 阴影贴图                         当前要找 "ShadowCaster"
│    灯光空间再剔除一次，仍匹配同一个 Pass
│    SetPass → 绘制
│         顶点阶段（灯光空间）→ 光栅化 → 着色阶段 → 输出合并写阴影图
│
├─ Forward Opaque                   先按 Queue 排序（例如 2000）
│    ├─ 要找 "ForwardBase"
│    │    找到 → SetPass → 绘制
│    │         顶点阶段 → 光栅化 → 着色阶段（主光+环境+光照贴图+采阴影）→ 输出合并写颜色+深度
│    └─ 要找 "ForwardAdd"（点光 1）
│         找到 → SetPass → 绘制
│              顶点阶段 → 光栅化 → 着色阶段（只算这盏灯）→ 输出合并叠加颜色
│       要找 "ForwardAdd"（点光 2）
│         同上，再完整走一遍「顶点阶段 → 着色阶段」
│
├─ Skybox
└─ Forward Alpha                    这个物体 Queue=2000，进不了这一步
```

同一份网格被画了 4 次（深度、阴影、Base、Add×2 里的深度若与阴影共用则以实际开启项为准；上表按「深度图 + 阴影 + 主着色 + 两盏加灯」计）。每次换的是 Pass，不是物体副本。

---

## 10. SRP 对照（本工程当前未使用）

URP/HDRP 把「当前步骤要找谁」暴露成 C#。`DrawRenderers` 时往 `DrawingSettings` 里塞 `ShaderTagId`，那个字符串就是 LightMode：

```csharp
var drawingSettings = new DrawingSettings(
    new ShaderTagId("UniversalForward"),
    sortingSettings);

context.DrawRenderers(cullResults, ref drawingSettings, ref filteringSettings);
```

URP 常见名字：`ShadowCaster`、`DepthOnly`、`UniversalForward`、`SRPDefaultUnlit`。没写 `LightMode` 时 URP 当成 `SRPDefaultUnlit`，不是 Built-in 的 `Always`。

Queue 仍然负责筛范围和排序；Pass 匹配仍然是字符串全等。变的只是步骤表从原生代码换成了 ScriptableRenderPass。

---

## 11. 速查

**Q：Pass 是什么？**  
A：一次完整的 GPU 绘制配方（程序 + 状态）。管线某一步匹配到它，就 `SetPass` 后把该 SubMesh 再画一遍。

**Q：LightMode 从哪来？**  
A：从当前引擎步骤来。Built-in 写死在 `Camera.Render()` 里；SRP 写在 `DrawingSettings` 的 `ShaderTagId` 里。Shader 只负责有没有同名 Pass。

**Q：当前步骤是哪一步？**  
A：`Camera.Render()` 执行到的 Depth / 阴影 / Opaque / Alpha 这些会扫 Renderer 的代码。剔除、天空、后处理不算。

**Q：Queue 和这些步骤谁先谁后？**  
A：步骤在外，Queue 在内。先走进 Opaque 或 Alpha，再用 Queue 筛选和排序，最后才按 LightMode 找 Pass。

**Q：找不到对应 Pass 会怎样？**  
A：这一步跳过该物体，不会借用别的 Pass。常见表现是没阴影、或阴影有但主着色没有。

**Q：Name 和 LightMode 有什么区别？**  
A：`Name` 给 `UsePass` 引用；`LightMode` 给管线步骤匹配。写错一边，另一边对不上。

**Q：顶点阶段、着色阶段在 Camera.Render 的哪一步？**  
A：不在树上另占一步。它们在每一次「匹配到 Pass 之后的绘制」内部：顶点阶段 → 光栅化 → 着色阶段 → 输出合并。深度 / 阴影同样有顶点阶段和着色阶段，只是着色阶段几乎不算光照、输出合并只写深度。

**Q：深度步骤是不是只有顶点、Forward 才有着色？**  
A：不是。深度和阴影的 `ShadowCaster` 也跑着色阶段（镂空裁切等），只是通常不写颜色，结果写进深度/阴影图而不是颜色缓冲。

**Q：后处理在哪个阶段？**  
A：默认在 **Forward Alpha 之后**，本相机场景画完、准备结束之前。不扫物体、不匹配 LightMode；对已画好的整张图做全屏着色。SSAO 一类可提前到不透明之后、透明之前，仍然不是物体 Pass。

**Q：Overlay 在哪个阶段？**  
A：要先分清是哪一种。材质 Queue `Overlay`(4000) 和 Screen Space-Camera UI 在 **本相机 Forward Alpha 末尾、后处理之前**。Canvas 的 Screen Space Overlay 在 **所有相机的 Camera.Render() 都结束之后**，后处理吃不到。

**Q：取景时说的「颜色 + 深度缓冲」在主流程哪一段？**  
A：在 **剔除之前的第 0 步：取景**。那时是指定并绑定这对目标，再按 Clear Flags 清空。场景颜色主要在 Opaque / 天空 / Alpha / 后处理写入这对颜色缓冲；场景深度主要在 Opaque 写入这对深度缓冲。Depth Texture 和阴影贴图不是这对缓冲。
