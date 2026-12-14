# Desktop CC v4 开发与验证

目标是 Windows 上可离线使用的轻量透明桌宠。角色、衣柜、动作、触摸、漫游、语音、专注计时和三语菜单应独立于网络可用。角色聊天与 Codex 是可选通道。保留当前透明窗口、右键菜单、双击助手、托盘找回、快捷键与拖放的操作习惯。

## 技术选择与职责

继续使用 ProjectSettings/ProjectVersion.txt 锁定的 Unity、Windows x64 Mono、Direct3D 11、内置渲染管线、IMGUI、Win32 和嵌入的 Newtonsoft.Json。项目没有自建服务端或关系数据库。现有设置与会话适合小型本地文件。新建数据库或切换 UI 框架会引入迁移和覆盖层行为风险，当前证据不足以支持这类改动。

| 入口 | 负责的行为 | 必须维持的边界 |
| --- | --- | --- |
| Assets/Editor/BuildV2.cs | BuildPrepared 烘焙必要资源、构建 Assets/V2/MintV2.unity | 版本由 FullPet.ReleaseVersion 提供。不要以其他导入或预览入口生成交付版 |
| FullPet、MotionPlayerV2、MintRigV2 | 角色生命周期、姿势过渡、姿态求解和手动相机 | 逻辑动作名与实际采样片段分开。盘腿和 W 坐可借用 B1。切人释放旧图和动态材质 |
| MotionLibraryV2、RandomMotions、MotionOptionsMenu | 共享动作包、角色动作、按角色禁用与预览 | 保持原有动作 ID 与姿势编号。自由放置只站立，特殊坐姿依赖支撑面 |
| OriginalMintLook、各角色 Outfit 和 Wardrobe | 造型绑定及显隐 | 在首个动画前采集绑定姿势，首次启用原皮才加载预制体。不能从正在播放的姿势推导绑定旋转 |
| DesktopMouseInput、DesktopShell、PopupWindowRegion | 输入线程、原生窗口、吸附、透明命中、弹窗裁剪 | 回调只做必要判定和排队。Unity 对象在主线程操作。异步轮廓与弹窗同帧裁剪用途不同 |
| PetMenu、CompanionTalk、PetVoice、WorkCompanion | 菜单、中日英、主动对话、语音与专注 | 用现有配色、滚动状态和快捷键。输入法确认与发送分开，专注时保留待答问题 |
| CharacterChatShelf、CharacterChat、SharedCharacterChats、CharacterChatReply | 按角色及话题保存草稿、待答消息和历史，连接共享聊天或 API | 中断保留下一条草稿。仅在用户明确选择后才删除远端历史 |
| CodexDesk、CodexConnection、CodexActivity、CodexApproval | 主线程协调、子进程协议、任务提醒、权限请求 | 只读目录与任务执行分离。未知请求拒绝，授权一次，不自动发送恢复的草稿 |
| Settings、AtomicFile、CodexDraftStore | 数据格式、替换文件与草稿恢复策略 | 文件层只负责一次提交，重试、提示、旧字段和备份策略由调用者决定 |

表中未写目录的运行时代码位于 Assets/Scripts。角色源素材目录为 Assets 下的 Mint、OriginalMint、Keqing、Lacrimosa、Dafeiyu 和 Columbina。Assets/Resources 有动态加载的菜单、语音、衣柜、原皮和着色器。Assets/StreamingAssets 的 mint-motion-v2.bundle 提供 29 个共享片段。不要用静态引用计数判断这些文件能否删除。

## 主循环与性能

1. Awake 读取配置并初始化角色、动作图、音频、相机与遮罩。非交互式基准和运行验证使用测试设置。
2. Update 消费输入、推进计时器和动作切换、处理异步结果。LateUpdate 求解骨架、放置窗口、更新视线和造型，再渲染相机。IMGUI 消费已完成的画面。鼠标线程只读取已发布的轮廓。
3. 角色、造型或可见性改变时，增加遮罩代次，拒收旧画面回读。渲染尺寸或采样数改变时重建目标，先清透明再展示。弹窗与角色的可点击区域保持独立。
4. 可选 30 或 60 FPS。默认静置约 20 秒后降至 15 FPS，交互时恢复。不可通过降低分辨率、减少动作、取消穿透或关闭物理获得指标改善。
5. 每帧路径避免文件和网络请求、重复资源查找、临时 LINQ 集合及重复读取原生名称。子进程消息在主线程有界消费，回调可能再次发请求。监控线程只在收到合法会话路径后启动，仅提交换行结束的 JSONL 行。
6. 比较版本时固定角色、像素、帧率、硬件和窗口状态。排除前 10 秒，保存完整 CSV。分别看工作集、进程私有内存、Unity 已分配、帧间隔及整机归一化 CPU。帧率受上限约束，GPU 占用和功耗需单独测量。

## 数据与兼容性

- 程序旁的 settings.xml 写出 mint 根节点，同时兼容旧版 settings 根节点，保留原有姿势与间隔字段、穿搭和分角色动作禁用项。缺失时正常初始化。读取损坏时保留原件，修复后重启。写入失败须显示状态，成功后才清除。
- codex-chats.json 是桌宠创建的聊天编号，codex-pending-projects.json 是待确认的项目关联。读坏时禁止覆盖或删除原件。
- %LOCALAPPDATA%\DesktopCCv3\CharacterChats 和 CodexDrafts 仍是 v4 的数据目录。草稿以账号身份定位文件，并区分项目新任务和已有线程。用户确认发送前不能自动提交。草稿写入保留强制刷盘与损坏文件备份。
- 写入先在同目录独占创建唯一临时文件，完成序列化再替换。失败时清理本次临时文件，不复用固定 .tmp。单文件替换不提供跨文件事务。不要将密钥、个人会话或草稿正文输出到日志或发布包。
- 修改时先核对 Git 状态。没有版本控制时，先保存源码、配置、元数据、安装版清单及发布包快照。检查 Unity 序列化字段、.meta GUID、反射、编辑器入口、资源名、命令行开关和旧配置迁移后再删除实现。保留与当前任务无关的修改。

## 构建和回归

从工程目录用 PowerShell 7 运行。build.ps1 自动匹配锁定的编辑器，也支持 -UnityExe 指定路径。需本机现有 Unity 许可和签名证书。不要把签名私钥放入工程。BuildV2 是可重新生成的测试成品，Evidence/v2 保留构建、签名和核验结果。

```powershell
./build.ps1
./tools/sign-release.ps1 -Directory ./BuildV2 -VerifyOnly
```

运行成品验证时使用可交互的 Windows 桌面。一次只跑一个实例，检查退出码、当次日志中的 MINT_V2_RUNTIME_PASS 和新生成的 Verification/result.txt。下次测试会覆盖结果，应按场景另存。工作陪伴需要两次启动，先写测试数据，再恢复。

```powershell
$exe = (Resolve-Path './BuildV2/desktop cc v4.exe').Path
$cases = 'storage-only','work-companion-test --seed-drafts','work-companion-test','chat-controls-test','character-chat-only','motion-options-only','mint-physics-only','original-mint-only','menu-only','scroll-only','pickup-hand-only','character-only','columbina-only','whale-only','appearance-touch-only','dialogue-only'
$out = New-Item -ItemType Directory -Path ("Evidence/v2/run-" + [guid]::NewGuid().ToString('N'))
foreach ($case in $cases) {
    $name = $case.Replace(' ','_')
    $log = Join-Path $out.FullName "$name.log"
    $arguments = '--verify --interactive-check --{0} -logFile "{1}"' -f $case,$log
    $player = Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden -PassThru
    if (!$player.WaitForExit(1200000)) { throw "Timeout in $case with PID $($player.Id)" }
    if ($player.ExitCode -or !(Select-String -LiteralPath $log -SimpleMatch 'MINT_V2_RUNTIME_PASS' -Quiet)) { throw "Check $log" }
    $report = Get-Item -LiteralPath './BuildV2/Verification/result.txt'
    if ($report.LastWriteTime -lt (Get-Item $log).CreationTime.AddSeconds(-1) -or (Get-Content $report.FullName -First 1) -notmatch '^PASS ') { throw "Missing fresh result for $case" }
    Copy-Item -LiteralPath $report.FullName -Destination (Join-Path $out.FullName "$name.txt")
}
```

- 只用 --verify --interactive-check 运行通用套件，包含 15 种状态之间的 210 组转换，每组 1,081 次采样。其他专项入口见 RuntimeVerification.cs。不要以通用套件代替专项。
- --file-drop-only 和 --mention-only 还需可用的本机 Codex、登录和相应的插件目录。默认验证不提交实际任务。--mention-live、--handoff-live、--live-character-chat 等真实调用必须单独评估费用与数据影响。
- 基准使用 --benchmark --fps 60 --seconds 26 --pixels 576，哥伦比娅再加 --columbina。读取 BuildV2/Measurements/日期_进程号/performance.csv。--measure-production 会使用实际配置，不能用于隔离测试。
- 构建日志和成品验证是目前的核验路径。没有安装 com.unity.pipeline 或 Unity Test Framework。不要把缺失的编辑器控制台检查写成通过。

## 本机安装、回滚和分发

确认当前桌宠已退出、BuildV2 的签名与测试通过后执行 `./tools/package-cc.ps1`。脚本从白名单暂存文件，验证二进制签名和 7z 完整性，再逐个替换变更文件，最后替换根目录发布包。普通写入异常会逆序回滚。强制断电或进程被终止时仍需人工核对。暂存区 Temp 不能替代持久备份。

回滚时退出桌宠，把先前核验过的发布包解压到空目录，核对哈希后按包内相对路径覆盖程序文件，并恢复同一份 7z。保留个人数据和用户额外文件。源码按审计清单逐项恢复，存在后续编辑时先合并。自签名不代表受公众信任，当前资源限本机个人使用，未取得相应许可前不公开发布。
