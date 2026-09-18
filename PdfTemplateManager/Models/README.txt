PP-OCRv6 model placeholder
==========================

The source package intentionally does not duplicate the large OCR model files.

Recommended clean workspace layout:

<system-root>\
  Models-or-shared-model-folder\
    det-medium\inference.onnx
    rec-medium\inference.onnx
  PDF-template-manager\PdfTemplateManager-v0.4.1\
  print-inspector\PackagingPrintInspector-v0.4.1\

The shared model folder name is NOT hard-coded. build-release.bat discovers a nearby
folder that structurally contains both Det and Rec ONNX models. You can also pass:

  build-release.bat -ModelRoot "D:\your\model-root"

or set environment variable:

  COSMETICS_OCR_MODELS=D:\your\model-root

During release publishing, the selected models are copied into publish\Models and
therefore into the portable ZIP and Windows installer. End users do not need to
install or locate the models separately.
