开发时请把共享 PP-OCRv6 ONNX 模型放在这里：

模型\
├─ det-medium\
│  └─ inference.onnx
└─ rec-medium\
   └─ inference.onnx

源码包不重复携带大模型文件。build-release.bat 构建发布版时会把模型复制进 publish\Models，最终便携包和安装包都会自带模型。
