共享开发模型目录

请放置：
模型\det-medium\inference.onnx
模型\rec-medium\inference.onnx

两个软件的 build-release.bat 会从工作区向上自动发现该模型包，并在发布时复制到各自的 publish\Models 中。
