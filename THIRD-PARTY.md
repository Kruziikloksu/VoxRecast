# VoxRecast 第三方许可与源码索引

VoxRecast 自有代码采用 [MIT](LICENSE)。本清单与 `notices/` 随 Windows x64 发布包一起提供。各第三方组件、模型和附带文件分别适用其原始条款。再分发时请一并保留相应的许可、署名及第三方声明。

## SenseVoiceSmall 模型

作者为阿里巴巴集团 FunAudioLLM / FunASR 团队。模型见 [SenseVoiceSmall 模型卡](https://huggingface.co/FunAudioLLM/SenseVoiceSmall) 和 [SenseVoice 项目](https://github.com/FunAudioLLM/SenseVoice)。包内的 `SenseVoice/model.int8.onnx` 和 `SenseVoice/tokens.txt` 来自 k2-fsa 发布的 [sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17](https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2024-07-17.tar.bz2)，本项目未修改这两个文件。

权重及衍生模型适用 [FunASR 模型开源协议 1.1](notices/SenseVoice-MODEL-LICENSE.txt)（[上游原文](https://github.com/modelscope/FunASR/blob/main/MODEL_LICENSE)）。协议要求注明出处及作者、保留相关模型名称。第 3 条列明仅供参考和学习使用。请同时阅读社区行为、终止及修订条款。应用的 MIT 许可不授予模型商用权。

## 随包分发的库

| 组件与来源 | 许可与随包文件 |
| --- | --- |
| [NAudio](https://github.com/naudio/NAudio/tree/v2.2.1) Core、WinMM、WinForms 2.2.1，Mark Heath（NuGet 标注 © 2023） | [MIT](notices/NAudio-LICENSE.txt)，另附 [Cockos WDL 重采样声明](notices/NAudio-WDL.txt) |
| [Microsoft.Win32.Registry](https://www.nuget.org/packages/Microsoft.Win32.Registry/4.7.0)、[System.Security.AccessControl](https://www.nuget.org/packages/System.Security.AccessControl/4.7.0)、[System.Security.Principal.Windows](https://www.nuget.org/packages/System.Security.Principal.Windows/4.7.0) 4.7.0 | .NET Foundation 及贡献者，[MIT](notices/DotNet-LICENSE.txt) 和 [第三方声明](notices/DotNet-NOTICES.txt)，三个包的相同文件各保留一份 |
| [sherpa-onnx 1.12.23](https://github.com/k2-fsa/sherpa-onnx/tree/v1.12.23)，Next-gen Kaldi 团队，Copyright 2019–2023 Xiaomi Corporation | [Apache-2.0](notices/Sherpa-LICENSE.txt)。托管 DLL 来自 [NuGet](https://www.nuget.org/packages/org.k2fsa.sherpa.onnx/1.12.23)，原生 C API 从上游源码构建，关闭 TTS、说话人分离、PortAudio 和 WebSocket |
| [ONNX Runtime 1.23.2](https://github.com/microsoft/onnxruntime/tree/a83fc4d58cb48eb68890dd689f94f28288cf2278)，Microsoft | [MIT](notices/ORT-LICENSE.txt) 和 [完整第三方声明](notices/ORT-NOTICES.txt) |

## 原生组件的依赖

构建配置见 [PrepareAssets.ps1](https://github.com/Kruziikloksu/VoxRecast/blob/v1.2.4/PrepareAssets.ps1) 及 [上游 CMake](https://github.com/k2-fsa/sherpa-onnx/tree/v1.12.23/cmake)。本构建不引入 sherpa-onnx 的 Piper 或 eSpeak NG 语音合成路径。

| 组件与对应源码 | 许可与声明 |
| --- | --- |
| [kaldi-native-fbank 1.22.3](https://github.com/csukuangfj/kaldi-native-fbank/tree/v1.22.3)、[kaldi-decoder 0.2.10](https://github.com/k2-fsa/kaldi-decoder/tree/v0.2.10) | [Apache-2.0](notices/Sherpa-LICENSE.txt)，原始许可证文本相同 |
| [kaldifst 1.7.17](https://github.com/k2-fsa/kaldifst/tree/v1.7.17) | [Apache-2.0 及作者说明](notices/KaldiFst-LICENSE.txt) |
| [OpenFst，sherpa-onnx-2024-06-19](https://github.com/csukuangfj/openfst/tree/sherpa-onnx-2024-06-19) | [Apache-2.0](notices/Sherpa-LICENSE.txt)，[版权声明](notices/OpenFst-LICENSE.txt) 和 [作者](notices/OpenFst-AUTHORS.txt) |
| [simple-sentencepiece 0.7](https://github.com/pkufool/simple-sentencepiece/tree/v0.7) | [Apache-2.0](notices/SimpleSentencePiece-LICENSE.txt) |
| [Kiss FFT，febd4ca](https://github.com/mborgerding/kissfft/tree/febd4caeed32e33ad8b2e0bb5ea77542c40f18ec) | [Mark Borgerding 版权声明](notices/KissFFT-COPYING.txt) 和 [BSD-3-Clause](notices/KissFFT-BSD-3-Clause.txt) |
| Eigen | [MPL-2.0](notices/Eigen-MPL2.txt)，附 [BSD](notices/Eigen-BSD.txt)、[MINPACK](notices/Eigen-MINPACK.txt) 和 [ONNX Runtime 声明](notices/ORT-NOTICES.txt) |

**MPL 覆盖文件的源码获取方式**　原生识别库使用 [Eigen 3.4.0 源码](https://gitlab.com/libeigen/eigen/-/archive/3.4.0/eigen-3.4.0.tar.gz)，编译时定义 `EIGEN_MPL2_ONLY`。ONNX Runtime 的 [依赖清单](https://github.com/microsoft/onnxruntime/blob/v1.23.2/cmake/deps.txt) 指向 [Eigen 1d8b82b 源码](https://github.com/eigen-mirror/eigen/archive/1d8b82b0740839c0de7f1242a3585e3390ff5f33.zip)。VoxRecast 未修改 Eigen 源文件。MPL 的源文件共享义务适用于其覆盖的文件，详见 [MPL 第 3 节](https://www.mozilla.org/en-US/MPL/2.0/#responsibilities)。

Windows、.NET Framework、系统安装的语音包及相关系统 API 由用户环境提供。其使用受相应微软或语音提供方条款约束，发布包不包含系统语音包。
