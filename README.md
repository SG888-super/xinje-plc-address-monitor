# 信捷实时监控助手

信捷 XD / XDP 工程地址占用与可用地址分析工具（Windows 桌面程序）。

选择 `.xdp` 工程后，工具直接读取压缩梯形图指令、全局变量表、寄存器注释和地址管理配置，按 PLC 型号容量整段显示各软元件区的 **已用 / 匿名 / 可用** 地址。保存工程后每 2 秒自动复查，不需要在信捷软件里打开“地址管理”。

当前版本：**v5**（自测 77 项通过）

![地址管理概览](docs/images/address-management.png)

![D 区地址表](docs/images/d-address-table.png)

## 功能

- **型号容量满段展示**：D / HD / CD / TD / C / T / M / HM 按 PLC 型号物理容量完整展开，不再停在程序最大使用地址，也不再套用旧的 D13300 上限。
- **信捷地址管理规则**：区分“用户未使用地址”和“程序自动管理的匿名地址”；支持工程地址管理自动/手动两种模式。
- **地址管理概览**：显示总点数、已用、已用最高、可用、可用最高、匿名、待核实、匿名范围及配置来源。
- **明细表与筛选**：每 10 个地址一组；支持全部 / 仅已用 / 仅未使用 / 仅匿名 / 待核实筛选，支持定位和导出当前表 CSV。
- **全局变量与注释**：全局变量表映射、地址管理寄存器注释以及指令中的中文变量名都会计入占用依据。
- **自动复查**：XDP 保存后文件变化即自动重新读取。

## 地址管理口径

以 XD5 / XDM 为例：

| 区域 | 总范围 | 默认匿名地址（程序保留） | 用户可用范围 |
| --- | --- | --- | --- |
| D | D0–D69999 | D35000–D69999 | D0–D34999 |
| HD | HD0–HD24999 | HD15000–HD24999 | HD0–HD14999 |
| CD / TD | CD0–CD4999 / TD0–TD4999 | CD3000–CD4999 / TD3000–TD4999 | 0–2999 |
| C / T | C0–C4999 / T0–T4999 | C3000–C4999 / T3000–T4999 | 0–2999 |
| M | M0–M69999 | M35000–M69999 | M0–M34999 |
| HM | HM0–HM11999 | HM7000–HM11999 | HM0–HM6999 |

- **自动模式**（`plcanon.xmd` 的 `<bAuto>true</bAuto>`）：使用 XDPPro 型号默认匿名区间。
- **手动模式**：使用工程 `plcanon.xmd` 保存的区间；手动表为空表示没有匿名地址，不会回退到默认值。
- “可用(未用)”不会把匿名地址算进去；匿名地址单独成列。
- 型号容量与默认匿名区间来自 XDPPro 3.8.1a 的型号地址管理数据，整理在 [`src/ModelCatalog.cs`](src/ModelCatalog.cs)。如果升级信捷软件后默认值变化，更新该文件即可。
- 更多细节见 [docs/USAGE.md](docs/USAGE.md)。

## 直接运行

下载仓库后运行：

[release/信捷实时监控助手.exe](release/信捷实时监控助手.exe)

Windows 10/11 自带 .NET Framework 4.x，通常不需要额外安装运行时。主程序旁边的 `app.ico` 用于显示窗口图标。

使用步骤：

1. 打开程序，点击“选择 .xdp”选择信捷 XDP 工程。
2. 查看“地址管理”和各个地址表页签。
3. 在信捷软件中保存工程后，工具会自动复查。
4. 导出的 CSV 默认保存到工程目录；如果不可写，会自动回退到桌面、程序目录或临时目录。

## 从源码构建

环境：Windows + .NET Framework 4.x（使用系统自带的 `csc.exe`）。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

构建脚本会：

1. 编译主程序和自测程序到 `build\`；
2. 运行 77 项自测；
3. 将主程序复制到 `release\信捷实时监控助手.exe`，并复制图标。

单独运行自测：

```powershell
.\build\PLCGuard.Check.exe --self-test
```

仓库附带 GitHub Actions 工作流 [`.github/workflows/build.yml`](.github/workflows/build.yml)，推送后会自动构建并上传 `release/` 作为构建产物。

## 目录结构

```text
xinje-monitor/
├─ .github/workflows/build.yml   GitHub Actions 构建
├─ docs/
│  ├─ USAGE.md                   详细使用说明
│  └─ images/                    界面截图
├─ release/
│  ├─ 信捷实时监控助手.exe         预编译主程序
│  └─ app.ico                    窗口图标
├─ src/
│  ├─ App.cs                     界面与导出
│  ├─ Engine.cs                  XDP 解析、地址占用与统计
│  ├─ ModelCatalog.cs            型号容量与默认匿名区间
│  ├─ Tests.cs                   自测
│  └─ app.ico                    程序图标
├─ build.ps1                     构建脚本
├─ CHANGELOG.md                  更新记录
├─ README.md
└─ .gitignore
```

## 已知限制

- 解析对象是 XDP 工程和 UNS 指令文本，未知或专用指令会列入“未覆盖”，相关空闲范围标记为“待核实”。
- 工具只分析工程中可见的指令、全局变量和地址管理注释；HMI、外部通讯等占用仍需单独核对。
- 地址容量和匿名区间是 XDPPro 3.8.1a 的型号数据快照；不同固件或新版软件可能有差异。
- 静态分析结果只能作为候选依据，不能替代实际联机核对。

## 文档与更新

- [详细使用说明](docs/USAGE.md)
- [更新记录](CHANGELOG.md)
