# VoxRecast · 转声筒

在 Windows 上按住快捷键说话，松开后将语音转成文字，再用系统安装的微软声音朗读。也可以先校对、改写文字，或直接打字朗读。

> **纯 AI Vibe Coding，未经人工代码审查。** 代码、构建脚本和文档均由 AI 生成。自动化测试不能替代人工审查或安全审计。使用前请自行评估风险，尤其是麦克风权限、全局快捷键和音频分享范围。

## 快速使用

1. 从 [Releases](https://github.com/Kruziikloksu/VoxRecast/releases/latest) 下载文件名以 `-win-x64.zip` 结尾的完整包。解压整个目录，运行 `VoxRecast.exe`。请保留 DLL 和 `SenseVoice` 子目录。
2. 选择录音设备、朗读输出设备和微软声音。中文识别默认使用本地 SenseVoiceSmall。中英文混说可以试用「SenseVoice 自动」。
3. 按住 **左 Alt** 说话，松开后自动朗读。录音没有固定时长上限，按钮显示已录时长。朗读期间可以录下一句，合成音按顺序播放。
4. 点击「全局按键」下方的按钮可录制组合键，也可以选择「仅窗口按钮」。取消勾选「松开后自动朗读」可先编辑文字。按 Esc 或点击「取消 / 停止」清空队列。如果组合键包含 Esc，请使用窗口按钮。

适用于 Windows 10 / 11 x64、.NET Framework 4.8。朗读需要系统安装相应语言的微软语音。若提示缺少 MSVC 运行库，可安装微软提供的 [Visual C++ x64 运行库](https://aka.ms/vs/17/release/vc_redist.x64.exe)。

长录音在后台分段识别，优先从停顿处切分，松开后合并文字。连续讲话时分段处可能有识别误差。识别速度跟不上录音时，待处理的片段会占用额外内存，松开后也需要等待剩余片段处理完。

## 数据与权限

默认识别模型随完整包提供，转写与朗读在本机进行。最小化后全局按键仍然生效，不拦截其他程序的快捷键。正常使用时，程序在录音期间打开麦克风，不保存录音或转写历史。配置保存在 `%LOCALAPPDATA%\VoxRecast\settings.txt`。首次运行会尝试读取旧版设置。

## 从源码构建

需要 Windows x64、PowerShell、.NET SDK、.NET Framework 4.8 开发包、Visual Studio 2022 的 C++ 桌面开发工具、Windows SDK 10.0.22621.0、CMake、curl 和 tar。建议使用较短的工作目录。执行命令前请先检查脚本。

```powershell
git clone https://github.com/Kruziikloksu/VoxRecast.git
Set-Location VoxRecast
.\Build.ps1
```

首次构建会联网下载模型和依赖，并从源码编译关闭内置 TTS 的 sherpa-onnx C API。主程序通过 Windows 语音 API 朗读。构建产物位于 `dist/VoxRecast/`，同级目录包含 ZIP 和 SHA-256 校验文件。若使用不同 Windows SDK，可将环境变量 `WinSDK` 指向包含 `Windows.winmd` 的 UnionMetadata 版本目录。

可选自测需要系统安装中文语音及中文语音识别组件。自测使用合成音，不采集麦克风。日志包含本机音频设备名称，窗口截图可能包含个人配置，请勿直接公开。

```powershell
$process = Start-Process .\dist\VoxRecast\VoxRecast.exe -ArgumentList '--self-test check.txt' -Wait -PassThru
$process.ExitCode
```

## 许可范围

VoxRecast 自有代码使用 [MIT 许可证](LICENSE)。第三方库与模型各自保留原有许可。**MIT 授权不覆盖 SenseVoiceSmall 模型权重。** 模型受 [FunASR 模型开源协议 1.1](notices/SenseVoice-MODEL-LICENSE.txt) 约束，其中包括署名、保留模型名称及参考和学习用途等条款。使用或再分发完整包前请阅读 [第三方许可与源码索引](THIRD-PARTY.md)。
