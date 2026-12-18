# Steam 客机通信实验

目标是确认两台装有探针的客机能否在未装任何暖暖插件的房主房间中发现对方，直接寻址并双向校验 256 KiB 测试数据。这里只测试 Steam 房间及 P2P 通道。探针不读写厨师资源、游戏存档、`prefer.txt` 或正式插件的外观包。探针使用频道 24175，正式插件使用频道 24176。

## 游戏内面板

将 ZIP 中的 `ChefSteamProbe.dll` 放入 `BepInEx/plugins/`，已有旧版时在游戏关闭后替换旧文件，只保留一份。面板默认显示在右上角，按 **F7** 可隐藏或重新显示。隐藏不影响收发、快捷键和日志。面板使用游戏语言，每约 0.2 秒更新。

- 顶行显示本机房间角色、四位短标识和声明修订号。客机有可用样本时显示到房主的单程延迟估计，单位为 ms。该数值仅针对游戏连接。
- 下方按已发现的探针列出对端。连接建立前或 Steam 未返回活动状态时显示“未确认”。“直连”和“中继”表示 Steam 当前报告的路径，队列字节数包含与同一对端的其他流量。原版房主没有探针时不占用对端行。
- 同一对端的发送和接收分别显示。发送完本地数据后先等待回执，收到校验确认才显示成功和耗时、平均速率。对方接收成功时显示“校验通过”。多档测试在发送侧附带当前序号。最后一次结果保留至下次同向测试或会话清除。
- F10 更新自己短标识后的修订号。可观察对端面板中同一标识后的数字是否增长。日志保留首包回执、帧时间及完整逐档结果。

## 三台机器的最短验证流程

1. 选择一个私人测试房。房主 H 保持原样。客机 A、B 在游戏关闭时各将一份相同的 `ChefSteamProbe.dll` 放入 `BepInEx/plugins/`。两台客机只需要已有 BepInEx 与相应的 Harmony 环境，无需安装厨房暖暖。实验结束后退出游戏并移除该 DLL。
2. H 建房，A 先加入，B 稍后加入。在 A、B 的 `BepInEx/LogOutput.log` 中确认 `ready`、`room-open`、`published`、`discovered` 和 `roster`。两名客机都应为 `guest`，`owner@...=-` 表示房主没有发布有效的探针声明。用对端的 `room-open local=XXXX` 对照本机的 `peer=XXXX`。
3. A 按一次 **F10** 更新成员数据。B 应看到 A 的声明尾号递增。F10 不发送测试载荷。B 加入时能够读取 A 已有的声明，也要单独记录。
4. 静置 10 秒后，A 按一次 **F8**，应有 `start targets=1`。B 记录 `verified id=N KiB=256`，A 记录相同 id 的 `complete id=N KiB=256`。再交换方向。单有 `published`、`discovered` 或 `helloElapsedMs` 不能判定数据传输通过。
5. 双向通过后，按 **F9** 依次发送 1、64、256、512、1024、2048 KiB，每个对端合计 3905 KiB。等最后一项完成，再静置 10 秒。对照前、中、后的 `window`。同方向正在传输时重复按键不会排入新的一轮。
6. 退房或重新建房后，记录 `room-close` 与下一次 `room-open`。A、B 各保留一份该轮日志。退出后再次启动可能覆盖旧日志。

可在另一个 PowerShell 窗口从游戏目录观察日志。

```powershell
Get-Content -LiteralPath 'BepInEx/LogOutput.log' -Tail 200 -Wait | Select-String -SimpleMatch 'Chef Steam Probe'
```

## 分场景记录

| 场景 | 观察点 |
|---|---|
| 原版房主 + 两名客机 | 房主无探针，两个方向各自有 verified 和 complete |
| 晚加入、退房、重连 | 旧成员离开后清除目标，重连后获得新的房间随机标识并重新发现 |
| 同机多玩家或分屏 | 观察 roster 中的 user 序号、Steam 成员位置、Machine、Engagement、Split 是否正确对应 |
| 大厅 → 地图 → 关卡 → 大厅 | 对照 scene、room-open、room-close，在不同阶段分别执行 F8 |
| 房主变化、重新组房、街机邀请 | 对照 owner、guest 与目标数，确认重新发现后可收发 |
| 三个对端均装探针 | 同一台机器按 F9，检查三个对端能否各自完成及总上传开销 |

## 实验边界与判读

- 进入房间后自动发布 `oc2.chefprobe.v1`，只含本次会话的随机标识与修订号。每 0.5 秒轮询成员，不依赖房主转发。实验期间可自动应答同房其他同版本探针发起的测试。F8/F9 向当前所有已发现的探针发起测试，仅用于约定好的测试房。
- `owner@i` / `guest@i` 是本次轮询中的 Steam Lobby 位置，可能变化。`user0=@i/...` 按游戏的 PlatformID 匹配，`@-1` 表示暂未匹配，应结合玩家就绪、分屏与场景状态判断。四位短标识仅供日志对照。探针不打印完整 Steam ID。
- 原版在频道 1、2 处理游戏与语音。实验使用频道 24175 可靠收发，复用游戏已有的 Steam 会话请求处理。探针不主动接受或关闭底层会话，不替换游戏的断线处理。`relay=1` 表示使用 Steam 中继，仍可验证无需游戏房主转发。独立频道会与同一对端共享连接，需关注带宽影响。
- 每块最多 8 KiB 载荷，另有 36 字节头。双方核对会话标识、测试序号、长度、偏移及全部确定性伪随机字节。按本机所有对端合计 256 KiB/s 限制数据载荷，允许最多 16 KiB 突发。握手、回执、Steam 封装和重发另计。
- `helloElapsedMs` 是发起至握手回执时间，包括可能的发现等待和重试。`firstAckMs` 是本档开始到首块回执时间。`elapsedMs` 和 `KiBps` 包含限速与最终回执时间。它们无法单独给出单向首包延迟或链路最大吞吐。
- `window busy=True` 表示上一采样窗口有探针收发任务，含握手与等待。`meanMs` / `peakMs` 为 Update 间隔，含切场景等影响。`hostOneWayMs` 来自游戏客机对房主的可靠连接平均单程估计，0 或 NA 可能表示尚无样本。`queueBytes` 是整个对端连接的排队字节。短测试可能跨不过完整采样窗口，用 F9 对比同场景空闲时段。
- 若无 `room-open`，优先核实插件加载和该模式实际采用的传输层。若 `targets=0`，先检查两端成员声明。若有发现但握手超时，检查 `session-request`、`session-failure` 和 `error`。`tx-timeout`、`rx-timeout`、`corrupt`、`send-failed` 或传输中途关房均应记录为未完成。重试前先确认本轮已结束。

## 本地构建与离线回归

在仓库根目录执行。非默认安装路径可设置 `OC2_GAME_DIR`，Mono 脚本可传 `-GameDir`。

```powershell
dotnet build tools/research/steam-probe/ChefSteamProbe.csproj -c Debug
dotnet run --project tools/research/steam-probe/tests/ProbeTests.csproj
./tools/research/steam-probe/tests/Run-Mono.ps1
```

独立产物位于 `bin/Debug/net35/ChefSteamProbe.dll`，不构建正式暖暖插件。离线回归仅对共用的 Transfer 源码模拟收发，不启动游戏或调用 Steam。覆盖三对端并发、反向收发、六档载荷、总限速、握手重试、过期会话、截断、损坏、超时与重启。实际 Harmony 加载、Steam 互通、身份映射、关卡生命周期和游戏延迟仍需实机验证。
