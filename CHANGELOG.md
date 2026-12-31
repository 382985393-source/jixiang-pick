# 2.1.1 · 2026-12-31

首次在 GitHub 公开发布。提供中英文 Windows 便携版和离线源码包。新增依赖清单、离线恢复与构建前校验。修正英文界面、报告和扩展的单复数显示。更新 CI 示例及许可、下载和构建说明。

First public GitHub release. Includes both Windows languages and an offline source bundle. Adds a dependency manifest, offline restore and verification before building. Corrects singular counts in Studio, exported reports and the extension. Updates the CI example, licensing links and installation instructions.

# 2.1.0 · 2026-12-30

新增本地一键修复与三宽度复测、网页缓存试修与 CSS 导出、长页面截图、按元素合并的修复证据和离线报告。网址支持受限跳转、按需动态渲染和具体失败提示。桌面及设计工作台中英文同步。

Both editions add quick local fixes, checks at three widths, cached website previews, CSS export, extended screenshots, grouped evidence and standalone reports. Public pages support bounded redirects, optional script rendering and specific failure messages.

# 2.0.0 · 2026-12-30

中英文新增设计工作台、三种宽度截图、问题定位、方案对比、变更和回退、项目规范、经授权的 AI 评审和修改后重测。新增可单独加载的浏览器扩展及 CI 检查入口。保留经典高分屏离线工具。第三方组件见 NOTICE.md。

Both editions add Pick Studio with three rendered widths, issue locations, design comparisons, source changes, undo, project context, consent-based assistant reviews and automatic rechecks. Includes an optional browser extension and CI checks. Retains the classic high-DPI offline application. See NOTICE.md for bundled components.

# 1.3.2 · 2026-12-30

中英文窗口启用逐显示器高分屏适配，修复系统放大后字体和控件模糊的问题。内置渲染对照使用独立标尺核对根字号的实际像素换算。保留程序配套的 .exe.config 文件。

Both language editions now use per-monitor scaling for sharper text and controls. The built-in rendering checks measure actual root font conversion with an independent reference. Keep the matching .exe.config files.

# 1.3.1 · 2026-12-30

统一单独文本框与关联样式的对比度检查。页面先应用层叠和尺寸约束，避免多于 250 条声明时虚增告警，保留独立样式风险提示。新增 12 项回归并补齐自检日志。中英文功能同步。

Unified textarea contrast and linked style handling. Page checks use the cascade and final dimensions before counting risks. Standalone CSS checks remain available. Fixed inflated counts above 250 declarations and added 12 regressions and detailed self-test logs to both builds.
