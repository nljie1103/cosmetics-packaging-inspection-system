这里放两个软件共享的 PP-OCRv6 模型。

推荐结构：
模型\
├─ det-medium\
│  └─ inference.onnx
└─ rec-medium\
   └─ inference.onnx

也兼容老师原始命名，只要“模型”目录下一层有一个名称包含 det 的模型目录和一个名称包含 rec 的模型目录，且各自直接包含 inference.onnx。
构建脚本会自动向上找到本目录，不依赖盘符或 Windows 用户名。
