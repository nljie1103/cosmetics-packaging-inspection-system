PP-OCRv6 model placeholder
==========================

This source package shares the same PP-OCRv6 Det + Rec model bundle as
PDF Template Manager. Large model files are not duplicated in source control.

build-release.bat discovers the clean workspace's nearby shared model folder.
You can override discovery with:

  build-release.bat -ModelRoot "D:\your\model-root"

or environment variable:

  COSMETICS_OCR_MODELS=D:\your\model-root

Published and installed builds include their own copy under Models, so the target
computer does not need a separate model folder.
