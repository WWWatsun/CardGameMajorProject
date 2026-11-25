# Báo cáo Đồ án Tốt nghiệp — HCMUT (Overleaf Project)

Cấu trúc thư mục LaTeX mô-đun hóa được hợp nhất từ hai chuyên đề **Gameplay (Combat, Design Patterns, Behavior Tree, Map Generation, ScriptableObject)** và **Phân hệ Mạng Nhiều Người Chơi (Host-Authoritative Multiplayer)**.

## Cấu trúc thư mục

```text
BaoCao_DoAnTotNghiep_HCMUT/
├── chapters/
│   ├── Chapter1.tex    # Chương 1: Tổng quan (Lý do, Mục tiêu, Phạm vi, Cấu trúc)
│   ├── Chapter2.tex    # Chương 2: Kiến thức nền tảng, Mẫu thiết kế & ScriptableObject
│   ├── Chapter3.tex    # Chương 3: Thiết kế & Hiện thực Gameplay (Combat, BT Boss AI, Map)
│   ├── Chapter3b.tex   # Chương 4: Phương pháp & Thiết kế Hệ thống Mạng
│   ├── Chapter4a.tex   # Chương 5: Hiện thực Phân hệ Mạng & Tích hợp Gameplay
│   ├── Chapter4b.tex   # Chương 6: Kiểm thử và Đánh giá
│   └── Chapter5.tex    # Chương 7: Tổng kết (Kết luận, Hạn chế, Hướng phát triển)
├── Images/             # Hình ảnh minh họa (BehaviorTree, kiến trúc...)
├── bkthesis.sty        # Gói định dạng luận văn HCMUT (XeLaTeX, font, lề, header/footer)
├── cs.sty              # Gói macro kỹ thuật, toán học, bảng biểu và TikZ
├── Dissertation.tex    # Tệp chính (Main document)
├── refs.bib            # Cơ sở dữ liệu tài liệu tham khảo BibTeX
└── README.md           # Hướng dẫn cấu trúc và biên dịch
```

## Hướng dẫn biên dịch trên Overleaf

1. Nén thư mục `BaoCao_DoAnTotNghiep_HCMUT` thành `.zip` hoặc tải toàn bộ thư mục lên Overleaf.
2. Vào **Menu -> Compiler** chọn **XeLaTeX** (bắt buộc vì sử dụng `fontspec` cho tiếng Việt với Times New Roman & Consolas).
3. Đặt **Main document** là `Dissertation.tex`.
4. Nhấn **Recompile**.
