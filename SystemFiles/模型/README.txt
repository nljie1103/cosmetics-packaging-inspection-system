将共享 PP-OCRv6 ONNX 模型放在这里：

模型\
├─ det-medium\
│  └─ inference.onnx
└─ rec-medium\
   └─ inference.onnx

两个软件的 build-release.bat 会自动向上查找这一共享模型目录，并在发布时分别复制到各自 publish\Models 中。
