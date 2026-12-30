# Ảnh chụp cho README

`tsufiles-<trang>-<ngôn ngữ>.png`: cửa sổ chính ở kiểu giao diện Cú đêm tối (mặc định của bản cài mới), sinh từ test
giao diện headless - không chụp tay, không sửa ảnh. Đổi giao diện thì lấy ảnh mới từ CI Windows (artifact
`ui-screenshots-rest` của workflow CI); không dùng ảnh sinh trên Linux vì chữ trong đó theo Linux, không phải Explorer:

```bash
gh run download <run-id của ci.yml> -R tsumind-org/tsufiles -n ui-screenshots-rest -D /tmp/anh
for f in home general; do for l in en vi; do
  cp /tmp/anh/readme-$f-$l.png assets/screenshots/tsufiles-$f-$l.png
done; done
```

Ảnh của website (`website/public/anh/page-*-vi.png`) sinh theo `website/README.md`.
