把共享 PP-OCRv6 ONNX 模型放在本目录：

模型\
├─ det-medium\
│  └─ inference.onnx
└─ rec-medium\
   └─ inference.onnx

构建脚本也兼容其它文件夹名称，只要某个直接子目录包含 Det inference.onnx，另一个直接子目录包含 Rec inference.onnx。
