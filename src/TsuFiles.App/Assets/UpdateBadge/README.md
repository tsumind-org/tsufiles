# Huy hiệu "bản cũ" - chấm than vàng/đỏ (APP_INTEGRITY.md mục 2.6, phiếu HD9R)

**Không sửa tay.** Tệp sinh bằng công cụ chung của bộ quy ước, chỉ giữ những cỡ app dùng (cùng đầu vào ⇒ cùng byte):

```bash
cd website   # sharp đã có trong website/node_modules (npm ci)
node ../.standards/templates/update-badge/ghep-huy-hieu.mjs \
  --icon ../src/TsuFiles.App/Assets/Icons/tsufiles.png --ra <thư mục tạm> --ten tsufiles --hc
# chép tsufiles-<mức>[-hc].ico, tsufiles-<mức>[-hc]-{48,128}.png vào đây
cp ../.standards/templates/update-badge/ico/badge-update-*.ico ../src/TsuFiles.App/Assets/UpdateBadge/
```

| Tệp | Dùng ở |
| --- | --- |
| `tsufiles-<mức>[-hc].ico` | biểu tượng khay (`TrayService`) |
| `tsufiles-<mức>[-hc]-48.png` | logo đầu thanh điều hướng (30 px) |
| `tsufiles-<mức>[-hc]-128.png` | logo trang Giới thiệu (72 px) |
| `badge-update-<mức>[-hc].ico` | overlay nút thanh tác vụ (`ITaskbarList3::SetOverlayIcon`, `TaskbarOverlay`) - chép nguyên từ bộ quy ước |

`<mức>`: `warning` (chậm 1 bản), `critical` (chậm ≥ 2 bản); `-hc`: Windows bật tương phản cao. Đổi logo (`assets/brand`) ⇒ chạy lại.
