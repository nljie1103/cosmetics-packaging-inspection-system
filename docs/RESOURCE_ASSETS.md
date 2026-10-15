# 共享模型与测试样本

仓库根目录 `模型/`、`testcases/` 保留原始目录及完整文件；大文件采用 Git LFS。

`resources-2026-10-12` Release 中的原始 ZIP 作为备份保留。

## 原始档案校验

- 模型 ZIP SHA-256：`f9f2b2481b780c870bc90cb20c7b1f8a58110917bc962791ca50e5198f50ec7c`
- 测试 ZIP SHA-256：`9c43d3224bfe9176ade0c235edc894f2e26a7f9e6125c257fda1aa93a1b916b1`

## 克隆与下载模型

```powershell
git lfs install
git clone https://github.com/nljie1103/cosmetics-packaging-inspection-system.git
cd cosmetics-packaging-inspection-system
git lfs pull
```

## 各文件 SHA-256

| 仓库相对路径 | 字节 | SHA-256 | 存储 |
|---|---:|---|---|
| `testcases/real/7-1.bmp` | 98305078 | `dc6a3bf63a0c1202310790e53f6603600680c74b4c3df6f8389ddfc28b7bf902` | Git LFS |
| `testcases/real/7.bmp` | 98305078 | `b4b86772511f6c1d1fdb1367b3af13e17f6257ae2ba5170005ec3736e95d60fe` | Git LFS |
| `testcases/real/9-1.bmp` | 98305078 | `72c70126845023abff63d7b96c0259851e075649339f24e5971b20cca72623fb` | Git LFS |
| `testcases/real/9.bmp` | 98305078 | `9f496caf60aa4f538ad451e3889c3b1972fc0b1282551e4ebbd5818cacbc54db` | Git LFS |
| `testcases/special.pdf` | 768514 | `f90ff082553e870cb9520cf2c966b6c2f54373ce5c076919739d123cb2c40d15` | Git |
| `testcases/template/221-2604034-62076-HYNTOOR黑兔底妆提亮液外箱贴标稿2026.7.9.pdf` | 559881 | `43e2c40b293cdd1cd491c978a81bab26358b3dd76bb6c1c975db1511707d397a` | Git |
| `模型/det-medium/.msc` | 300 | `1102d10839e2aaa04bd1165c766053a3a2b0d1dd23f7cf20233b12f4651600b9` | Git |
| `模型/det-medium/.mv` | 36 | `73dbf6d1685f1f6f5da08df9c0590cfe11eb7db15e5d95a745ba66189705c895` | Git |
| `模型/det-medium/README.md` | 16089 | `3046e3aab0194a2291bb3941c93b980c2b3a938a24a5be88354968f6d6187ac8` | Git |
| `模型/det-medium/configuration.json` | 71 | `2e1c5a9e1cdae7ee2a28ac27d4e25172029cfa661cbeb4418f6be9998ef02f79` | Git |
| `模型/det-medium/inference.json` | 312150 | `0f1a7ec35da36173529c7a60238b7f7919e3831929c3f700ad90ad4896adecd5` | Git |
| `模型/det-medium/inference.onnx` | 62032837 | `eb13b44b25bb36f89528b68720af8a61d9cf381176107f465db1757b65d086e1` | Git LFS |
| `模型/det-medium/inference.yml` | 886 | `7298d5ead546584af2504d03355f881ac7a7bc0eb1e282d3e159277c1d0af871` | Git |
| `模型/rec-medium/.msc` | 228 | `bf6698dee6ab1c41dd4c2a11a439a5dec4065346ec1954b598df2113ddf02e11` | Git |
| `模型/rec-medium/.mv` | 36 | `e4ac6946567f41602fb493ba4d613081ac9899b3da057c3aed6a93ac23f5974c` | Git |
| `模型/rec-medium/README.md` | 16587 | `ebce8d28436623ecab4952e24935aed86b3f8ecaf8f8736b92d5544f60fae1e9` | Git |
| `模型/rec-medium/inference.json` | 1895084 | `5b7b2c39f531ff16423d579e1aa5a152f1860162784c8901d4df8d8481b06475` | Git |
| `模型/rec-medium/inference.onnx` | 76554979 | `9c09abf0957f7968c7586464b7397b84ad2387a0497a351af40e9acc71b673ba` | Git LFS |
| `模型/rec-medium/inference.yml` | 150581 | `0250eb51a73e66391a64c9d53d34151a9e76ff9ba149941c1771a5db93300ff7` | Git |
