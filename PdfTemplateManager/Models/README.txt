PP-OCRv6 模型目录
=================

本项目不把几百 MB 的模型文件打进源码 ZIP。

程序会自动寻找以下几种老师常见目录布局：

1) Models\PP-OCRv6_medium_det\...onnx
   Models\PP-OCRv6_medium_rec\...onnx

2) Models\det-medium\...onnx
   Models\rec-medium\...onnx

3) Models\paddle-models-onnx\...

4) 开发机老师资源目录：
   C:\Users\jack\Desktop\jiqixuexi\pdf\paddle-models-onnx
   C:\Users\jack\Desktop\jiqixuexi\pdf

Rec 模型还需要配套字符字典，或者 inference.yml / inference.json 中内嵌的 character_dict。
程序不会在模型缺失时静默切换到 Tesseract、Windows OCR 或在线 OCR。

建议在你的电脑运行：
    powershell -ExecutionPolicy Bypass -File scripts\prepare-models.ps1

该脚本会优先从老师资源目录复制现有 PP-OCRv6 ONNX 模型到本项目 Models 目录；
如果使用 -DownloadOfficial 参数，则可从 PaddlePaddle 官方 Hugging Face 仓库下载公开 ONNX 模型。
