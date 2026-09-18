化妆品外包装印刷质量检测软件系统（源码 v0.4.2）

推荐把整个目录放在任意位置：
化妆品外包装印刷质量检测软件系统\
├─ 模型\
│  ├─ det-medium\
│  └─ rec-medium\
├─ PDF印刷模板管理软件\PdfTemplateManager-v0.4.2\
└─ 实时印刷质量检测软件\PackagingPrintInspector-v0.4.2\

两个软件分别双击各自 build-release.bat。
构建时只读取共享模型目录中的 Det/Rec 模型；发布后每个软件的 publish\Models 会各自带一份运行所需模型。
