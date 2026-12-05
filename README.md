# ClaudeWEBg：Claude 后面的动态壁纸

ClaudeWEBg 在 Windows 上把 **Wallpaper Engine 的壁纸**放到 Claude 桌面端窗口后面播放，同时把 Claude 窗口调成半透明，让壁纸透出来。场景、视频、网页三种壁纸都能用，场景壁纸也会正常动起来。开了好几个 Claude 窗口时，每个窗口各垫一张；接了多块显示器时，每个窗口跟着自己所在那块屏幕的桌面壁纸。

*Plays a Wallpaper Engine wallpaper (scene, video or web) behind the Claude desktop app on Windows and makes the Claude window translucent so it shows through. Unofficial. Built on [NQK923/claude-desktop-background](https://github.com/NQK923/claude-desktop-background).*

> 这是非官方工具，和 Anthropic、Wallpaper Engine 都没有关系。它不改 Claude 本身，只是自己开一个窗口垫在 Claude 下面，再用标准的 Windows 接口调 Claude 窗口的不透明度。
>
> 本项目是在 [NQK923/claude-desktop-background](https://github.com/NQK923/claude-desktop-background) 的基础上改出来的，详见下面的[致谢](#致谢)。

## 它能做什么

**动态壁纸垫在 Claude 后面**
- 壁纸由 Wallpaper Engine 自己渲染，所以动画、粒子、视频都和桌面上一样。本工具不截屏，也不转码
- 壁纸紧贴在 Claude 窗口下面，Claude 移动、缩放、最小化、切换虚拟桌面时都会跟着走
- 圆角跟着 Windows 11 走：平时是圆角，最大化或贴边时变成直角，壁纸不会从窗口角上露出来
- 打开、还原、最大化、贴边时有动画处理：Claude 先保持不透明，等 Windows 的动画结束再淡入，壁纸不会从动画边缘漏出来

**选哪张壁纸**
- 自动找到 Steam 各个库里订阅的创意工坊壁纸、Wallpaper Engine 自带的壁纸和「我的项目」里的壁纸。托盘菜单按 场景 / 视频 / 网页 / 自带 分组，并带预览缩略图。预设（preset，别人在某张壁纸上存好的一套设置）也能放，前提是它依赖的原壁纸也订阅着
- 壁纸有两个来源，可以在托盘菜单最上面选，也可以按 `Ctrl+Alt+W` 来回切换：
  - **跟着桌面**：始终播放 Wallpaper Engine 在 Claude 窗口所在那块屏幕上放的那张（窗口跨两块屏幕时，算占面积大的那块）。你在 Wallpaper Engine 里换了壁纸，或者把 Claude 拖到另一块屏幕上，Claude 后面 2 秒内会跟着换。第一次启动默认用这个
  - **我选的**：你自己在「选壁纸」里挑的那张。切回「跟着桌面」时它会被记住，按一下快捷键就能切回来
- 可以随机换一张，也可以设成每 15 分钟、30 分钟或 1 小时自动轮换

**看清壁纸，也看清字**
- 用 Claude 时和切到别的程序时可以分别设不透明度（40%～100%，默认分别是 88% 和 75%）
- `Ctrl+Alt+K` 偷看：Claude 淡到 30%（字还看得清），壁纸露得更多。偷看期间点击会穿透 Claude，不会误点到按钮。再按一次、在壁纸上点一下或切到别的程序，Claude 就会淡回来
- `Ctrl+Alt+J` 看清字：和偷看正好相反，Claude 渐变到「看清字时的不透明度」（默认 85%，可选 70% 或 100%），字一下子变实，壁纸在后面暗下去。再按一次退回平时的不透明度。它会一直保持，切到别的程序也不退，开始偷看时会自动结束。Windows 只能整窗调不透明度，所以没法只让字变实而背景保持全透（试过「颜色键」，Claude 的窗口不吃这一招）
- 配套的「黑玻璃」主题把 Claude 改成纯黑背景、白字，半透明时字最清楚、壁纸不发灰（可选，见下文）

**多个 Claude 窗口**
- 每个 Claude 窗口各垫一张壁纸，各放各的，可以一个跟着桌面、一个放自己选的
- 偷看、看清字、`Ctrl+Alt+W` 切换来源、选壁纸、随机换、自动轮换和四个不透明度，都只改**当前窗口**：前台是 Claude 窗口时就是它；前台不是 Claude 时（比如打开了托盘菜单），就是最后用过的那个 Claude 窗口（窗口多于一个时，菜单里会写明）
- 新开的窗口，以及重启工具后的窗口，沿用你最近一次改过的设置。只开一个窗口时，用起来和以前完全一样
- 「启用」「壁纸声音」「最多垫几个窗口」「开机自启」对所有窗口一起生效
- 「最多垫几个窗口」可以选 1 个、2 个、3 个或全部（默认全部）。窗口多于上限时，最近用过的那几个有壁纸，其余的保持不透明；切到没有壁纸的窗口，它会从最久没用的窗口那里接过壁纸
- 托盘图标的提示里会显示现在有几个窗口垫着壁纸

**其他**
- Claude 后面的壁纸默认不出声，因为同一张壁纸在桌面上也在放，声音交给桌面那份。想听的话，在托盘菜单里勾「壁纸声音」即可，不影响桌面。开着好几个窗口时，只有当前窗口后面那张出声，切到别的 Claude 窗口，声音也跟过去
- `Ctrl+Alt+B` 或双击托盘图标可以开关。关掉时 Claude 渐变回不透明，壁纸窗口也一起关掉，不再占用 GPU
- 退出、崩溃、注销时都会把 Claude 窗口恢复成不透明
- 可以设成开机自启；托盘图标会用当前壁纸的预览图

## 要求

- Windows 10 或 11，系统自带的 .NET Framework 4.x 就够，不需要另装别的
- Steam 版 Wallpaper Engine 2.x（要用它的 `-playInWindow` 命令）
- Claude 桌面端

## 安装和使用

1. 从 [Releases](../../releases/latest) 下载 `ClaudeWEBg.exe`，放进一个单独的文件夹。
2. 运行它，托盘里会出现一个图标。第一次启动时，它会直接播放 Wallpaper Engine 正在桌面上放的那张壁纸。
3. 右键托盘图标就能看到所有选项。想一直用的话，勾上「开机自启」。

exe 没有代码签名，第一次运行时 Windows SmartScreen 可能会拦一下，点「更多信息」→「仍要运行」即可。每个 Release 的说明里都附有文件的 SHA256，可以用来核对下载的文件；也可以按下文自己编译。

设置保存在 exe 旁边的 `settings.ini`。如果那个文件夹没有写入权限（比如放在 Program Files 里），就改存到 `%LOCALAPPDATA%\ClaudeWEBg`。日志 `claude-we-bg.log` 也在同一个地方，超过 1 MB 时会自动裁掉一半。

### 托盘菜单

| 菜单项 | 作用 |
| --- | --- |
| 启用 | 开关所有窗口的壁纸（`Ctrl+Alt+B`） |
| 偷看壁纸 | 让当前窗口暂时淡下去（`Ctrl+Alt+K`） |
| 看清字 | 让当前窗口暂时变实，方便看字（`Ctrl+Alt+J`） |
| 跟着桌面 / 我选的 | 当前窗口的壁纸来源（`Ctrl+Alt+W` 切换） |
| 选壁纸 | 按类型列出所有壁纸，带缩略图，选中的放到当前窗口后面 |
| 随机换一张 / 自动轮换 | 给当前窗口随机换一张；或每 15 分钟、30 分钟、1 小时换一张 |
| 重新加载壁纸 | 重新打开当前窗口的壁纸，壁纸卡住时用 |
| 四个不透明度 | 当前窗口在用 Claude 时、切到别的程序时、偷看时、看清字时各自的不透明度 |
| 壁纸声音 | Claude 后面的壁纸出不出声，默认不出声；多个窗口时只有当前窗口那张出声 |
| 最多垫几个窗口 | 1 个、2 个、3 个或全部（默认），最近用过的窗口优先 |
| 开机自启 | 登录 Windows 后自动运行 |
| 退出 | 退出，并把 Claude 恢复成不透明 |

### 命令行

可以把这些命令配到别的热键工具或 Stream Deck 上（除了开关和退出，都作用于当前窗口）：

| 命令 | 作用 |
| --- | --- |
| `ClaudeWEBg.exe --toggle` | 开关壁纸，同 `Ctrl+Alt+B` |
| `ClaudeWEBg.exe --peek` | 开始或结束偷看，同 `Ctrl+Alt+K` |
| `ClaudeWEBg.exe --read` | 开始或结束看清字，同 `Ctrl+Alt+J` |
| `ClaudeWEBg.exe --switch` | 在「跟着桌面」和「我选的」之间切换，同 `Ctrl+Alt+W` |
| `ClaudeWEBg.exe --next` | 随机换一张 |
| `ClaudeWEBg.exe --restore` | 退出，并恢复 Claude 窗口；程序已经被强制结束时，用它把 Claude 调回不透明 |

## 黑玻璃主题（可选）

`black-glass\` 是配套的 Claude Code 主题插件，效果是纯黑背景、白字。它用的是 Claude 官方的主题接口（`$.theme.set`），只在桌面端的 Code 标签页里生效。

为什么要用黑底：窗口不透明度为 a 时，屏幕上看到的是 a × Claude + (1 − a) × 壁纸。黑底只会把壁纸调暗，不会蒙上一层灰；白字在每个像素上都比底下亮 a × 255，所以不透明度调到 50% 左右，字也看得清。浅色主题就不行，白底会把壁纸冲淡。

安装方法：下载本仓库的源码，在源码目录下运行：

```powershell
claude plugin marketplace add .\black-glass
claude plugin install black-glass@claudewebg --scope user
```

装好后，新开的会话就是黑底。推荐搭配的不透明度是：用 Claude 时 55%，切走时 50%，偷看 30%。

如果你还用了 theme-examples 的 `/custom-theme`，要先在对应项目里 `/custom-theme off`，否则两个主题会互相抢。注意 `/custom-theme off` 会把当前会话的所有主题都清掉，黑玻璃也在内，这时输入 `/black-glass` 就能马上恢复（`/black-glass off` 只关当前会话的黑玻璃）。

`black-glass\hooks\make-colors.js` 和 `make-colors.d.ts` 是 Claude Code 写插件时提供的配色工具，按它的要求原样复制进来，没有改动。

## 原理

Wallpaper Engine 自带一条命令，能把任意壁纸开在一个独立窗口里播放：

```
wallpaper64.exe -control openWallpaper -file <壁纸文件> -playInWindow <窗口名> -width <宽> -height <高>
```

本工具给每个 Claude 窗口各开一个这样的窗口（窗口名依次是 `ClaudeWEBg`、`ClaudeWEBg 2`、`ClaudeWEBg 3`……），然后去掉它的标题栏、任务栏按钮，让它不响应点击，并始终紧贴在对应的 Claude 窗口正下方。Claude 不是最大化时，还会用窗口区域把这个窗口裁成和 Claude 一样的圆角。

（试过把这个窗口收成本工具窗口的子窗口：Wallpaper Engine 还在运行，但画面全黑。所以它保持为独立的顶层窗口。）

「跟着桌面」读的是 Wallpaper Engine 的 `config.json`：里面的 `monitormap` 把每块屏幕的设备路径对应到一个编号，`selectedwallpapers` 里的 `Monitor<编号>` 就是那块屏幕上的壁纸。本工具用 Windows 的接口查出 Claude 窗口在哪块屏幕、那块屏幕的设备路径是什么，再去这两张表里找。

## 代价和限制

- Windows 的不透明度只能作用于整个窗口，Claude 的文字也会跟着变淡。看不清的话，可以按 `Ctrl+Alt+J` 看清字、调高「用 Claude 时的不透明度」、换黑玻璃主题，或者按 `Ctrl+Alt+B` 临时关掉
- 做不到「背景全透、文字不透」：Claude 的主窗口创建时用的是不透明背景，没有开 Electron 的 `transparent` 选项，而这个选项只能在创建窗口时设置
- 每多垫一个 Claude 窗口，Wallpaper Engine 就多渲染一份壁纸，GPU 和 CPU 占用跟着涨（两个窗口放同一张也是两份）。窗口多了觉得卡，可以用「最多垫几个窗口」限制数量
- 应用程序类壁纸（application）放不了。「跟着桌面」时如果桌面换成了放不了的壁纸，托盘会弹提示，Claude 后面继续放上一张
- 有些新上传的壁纸需要 Wallpaper Engine 的测试版（beta）才能打开，Wallpaper Engine 自己会提示「需要更新版本」
- 半透明窗口要由 DWM 合成。实测 DWM 的 GPU 占用从约 2% 涨到约 10%，Wallpaper Engine 在窗口里渲染大约占一个 CPU 核心的 3%～6%。Claude 本身的响应速度没有变化
- 静音靠的是 `wallpaper64.exe -control applyProperties -location ClaudeWEBg -properties RAW~({"volume":0})~END`。`-location` 填的是 `-playInWindow` 的窗口名（第二个窗口起是 `ClaudeWEBg 2` 等），所以只作用于那一个窗口。`-control mute` 会把所有壁纸一起静音，所以没有用它。壁纸刚打开时会连发三次，以免还在加载的壁纸漏掉
- 壁纸的帧率、暂停规则沿用 Wallpaper Engine 自己的设置。如果 Wallpaper Engine 设了「其他应用程序最大化时：暂停」，Claude 最大化时壁纸会停在一帧上不动；想让它一直动，就把这一项改成「继续运行」
- 不能在截图和屏幕共享里隐藏壁纸：Windows 只允许程序对自己的窗口做这个设置，而壁纸窗口属于 Wallpaper Engine
- 工具被强制结束时，壁纸窗口会留在原处。运行 `ClaudeWEBg.exe --restore` 或重新启动工具，都会把它关掉
- 本项目不包含任何壁纸文件，播放的都是你自己 Wallpaper Engine 里的壁纸

## 自己编译

```powershell
powershell -ExecutionPolicy Bypass -File build.ps1
```

编译并运行测试（不需要 Claude 窗口，也不需要装 Wallpaper Engine，测试会在临时目录里造一个假的 Steam 库）：

```powershell
powershell -ExecutionPolicy Bypass -File tests\run-tests.ps1
```

GitHub Actions 会在每次推送时编译并跑测试；推送 `v` 开头的 tag 时，会自动发布 `ClaudeWEBg.exe` 到 Releases。

## 致谢

特别感谢 **[NQK923](https://github.com/NQK923)** 的 **[claude-desktop-background](https://github.com/NQK923/claude-desktop-background)**。ClaudeWEBg 就是在它的基础上改出来的。

原项目的做法是自己开一个窗口垫在 Claude 下面，再用标准 Windows 接口调 Claude 的不透明度，这个思路是它想出来的。下面这些也都来自原项目，主程序里至今仍有约三分之一的代码和原项目相同：
- 跟随 Claude 窗口移动、缩放、最小化、切换虚拟桌面
- 处理打开、最大化、贴边动画，让背景不漏出来
- Windows 11 的圆角
- 退出、崩溃、注销时恢复 Claude 窗口
- 开机自启和命令行参数
- 编译脚本、测试框架和 GitHub Actions 配置

ClaudeWEBg 在原项目上做的改动是：把静态图片换成 Wallpaper Engine 的动态壁纸，加上壁纸库扫描、「跟着桌面」（多屏时按屏幕分别跟）、每个窗口各自的壁纸和设置、偷看、看清字、静音和黑玻璃主题。

如果你只想在 Claude 后面放一张静态图片，推荐直接用原项目。它在这方面功能更全：支持模糊、调暗、染色、文件夹轮播，还能在截图和屏幕共享里隐藏背景。

*Many thanks to NQK923 for claude-desktop-background: the idea and much of the window-following code here come from it.*

也感谢 [Wallpaper Engine](https://www.wallpaperengine.io/) 提供 `-playInWindow` 命令行，是它让壁纸能开在独立窗口里。

## 许可

[MIT](LICENSE)。原项目的版权声明保留在 LICENSE 里。
