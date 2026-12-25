"""Unit tests cho filter/search/hints/merge của chatbot_lab (chạy không cần Ollama hay DB)."""

import unittest
from unittest.mock import patch

import chatbot_lab
from chatbot_lab import (
    TEST_QUESTIONS,
    clean_keyword,
    extract_max_price,
    extract_query_hints,
    filter_products_list,
    is_expired,
    merge_search_args,
    sanitize_product,
)

SAMPLE_CATEGORIES = [
    "Sữa",
    "Mì & đồ khô",
    "Nước giải khát",
    "Bánh kẹo",
    "Gia vị & đồ hộp",
]

SAMPLE_PRODUCTS = [
    {
        "id": 1,
        "name": "Sữa tươi tiệt trùng Vinamilk 1L",
        "categoryName": "Sữa",
        "unit": "Hộp",
        "costPrice": 20000,
        "sellingPrice": 32000,
        "barcode": "8934673000001",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 2,
        "name": "Mì Hảo Hảo tôm chua cay 75g",
        "categoryName": "Mì & đồ khô",
        "unit": "Gói",
        "costPrice": 3000,
        "sellingPrice": 4500,
        "barcode": "8934563138165",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 3,
        "name": "Nước ngọt Coca-Cola lon 330ml",
        "categoryName": "Nước giải khát",
        "unit": "Lon",
        "costPrice": 7000,
        "sellingPrice": 10000,
        "barcode": "8935049500001",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 5,
        "name": "Nước tinh khiết Aquafina chai 500ml",
        "categoryName": "Nước giải khát",
        "unit": "Chai",
        "costPrice": 3000,
        "sellingPrice": 6000,
        "barcode": "8935049500010",
        "expiryDate": "2025-12-31T00:00:00Z",
    },
    {
        "id": 10,
        "name": "Lốc 6 chai nước giải khát hương chanh Sprite 390ml",
        "categoryName": "Nước giải khát",
        "unit": "Lốc",
        "costPrice": 28000,
        "sellingPrice": 42000,
        "barcode": "8935049500099",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 20,
        "name": "Bánh quy bơ Danisa hộp thiếc 454g",
        "categoryName": "Bánh kẹo",
        "unit": "Hộp",
        "costPrice": 90000,
        "sellingPrice": 120000,
        "barcode": "8936000000020",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 25,
        "name": "Sữa chua ăn Vinamilk có đường lốc 4 hộp",
        "categoryName": "Sữa",
        "unit": "Lốc",
        "costPrice": 15000,
        "sellingPrice": 24000,
        "barcode": "8936000000025",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 26,
        "name": "Sữa bột Ensure Gold 850g",
        "categoryName": "Sữa",
        "unit": "Hộp",
        "costPrice": 500000,
        "sellingPrice": 720000,
        "barcode": "8936000000026",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 27,
        "name": "Nước mắm Nam Ngư 500ml",
        "categoryName": "Gia vị & đồ hộp",
        "unit": "Chai",
        "costPrice": 18000,
        "sellingPrice": 25000,
        "barcode": "8936000000027",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 30,
        "name": "Cà mìna thử khớp chuỗi con",
        "categoryName": "Đồ khác",
        "unit": "Cái",
        "costPrice": 1000,
        "sellingPrice": 5000,
        "barcode": "8936000000030",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 31,
        "name": "Nước tăng lực RedBull chai 150ml",
        "categoryName": "Nước giải khát",
        "unit": "Chai",
        "costPrice": 8000,
        "sellingPrice": 10000,
        "barcode": "8936000000031",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 32,
        "name": "Nước tăng lực Red Bull nắp đen 150ml",
        "categoryName": "Nước giải khát",
        "unit": "Chai",
        "costPrice": 8500,
        "sellingPrice": 11000,
        "barcode": "8936000000032",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 33,
        "name": "Trà xanh hương chanh Freeze chai 455ml",
        "categoryName": "Nước giải khát",
        "unit": "Chai",
        "costPrice": 9000,
        "sellingPrice": 12000,
        "barcode": "8936000000033",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
    {
        "id": 34,
        "name": "Trà ô long Tea Plus vị chanh 1 lít",
        "categoryName": "Nước giải khát",
        "unit": "Chai",
        "costPrice": 11000,
        "sellingPrice": 15000,
        "barcode": "8936000000034",
        "expiryDate": "2028-06-01T00:00:00Z",
    },
]


class TestChatbotLabSearch(unittest.TestCase):
    def test_mi_goi_matches_via_synonym_and_excludes_substring(self):
        res = filter_products_list(SAMPLE_PRODUCTS, keyword="mì gói")
        ids = [p["id"] for p in res["products"]]
        self.assertIn(2, ids)
        self.assertNotIn(30, ids)  # không khớp chuỗi con "mì" trong "mìna"

    def test_nuoc_ngot_matches_synonym_sprite_and_coca(self):
        res = filter_products_list(SAMPLE_PRODUCTS, keyword="nước ngọt")
        ids = [p["id"] for p in res["products"]]
        self.assertIn(3, ids)
        self.assertIn(10, ids)
        self.assertNotIn(5, ids)  # id 5 vừa hết hạn vừa là nước suối

    def test_typo_bahn_quy_matches_banh_quy(self):
        res = filter_products_list(SAMPLE_PRODUCTS, keyword="báhn quy")
        ids = [p["id"] for p in res["products"]]
        self.assertEqual(ids, [20])

    def test_expired_product_is_filtered_out_and_counted(self):
        self.assertTrue(is_expired(SAMPLE_PRODUCTS[3]))
        res = filter_products_list(SAMPLE_PRODUCTS)
        ids = [p["id"] for p in res["products"]]
        self.assertNotIn(5, ids)
        self.assertEqual(res["expiredFilteredOut"], 1)

    def test_total_and_shown_and_cost_price_stripped(self):
        res = filter_products_list(SAMPLE_PRODUCTS, limit=5)
        self.assertEqual(res["total"], 13)
        self.assertEqual(res["shown"], 5)
        self.assertEqual(len(res["products"]), 5)
        for p in res["products"]:
            self.assertNotIn("costPrice", p)
            self.assertNotIn("CostPrice", p)
        self.assertNotIn("costPrice", sanitize_product(SAMPLE_PRODUCTS[0]))

    def test_clean_keyword_strips_fillers_but_keeps_gia_vi(self):
        self.assertEqual(clean_keyword("nước suối gia"), "nước suối")
        self.assertEqual(clean_keyword("tương ớt giá bao nhiêu shop"), "tương ớt")
        self.assertEqual(clean_keyword("gia vị dưới"), "gia vị")
        self.assertEqual(clean_keyword("xem gia vi"), "xem gia vị")


class TestChatbotLabQuestionHints(unittest.TestCase):
    def test_q11_tim_sua_chua_duoi_20k(self):
        q = "tim sua chua duoi 20k"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        merged = merge_search_args(q, {"maxPrice": 20000}, hints)
        self.assertEqual(merged["keyword"], "sua chua")
        self.assertEqual(merged["category"], "Sữa")
        self.assertEqual(merged["maxPrice"], 20000)

    def test_q13_nuoc_suoi_gia_bao_nhieu(self):
        q = "nuoc suoi gia bao nhieu"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        self.assertEqual(hints.get("keyword"), "nuoc suoi")
        merged = merge_search_args(q, {"keyword": "nước suối gia"}, hints)
        self.assertEqual(merged["keyword"], "nước suối")

    def test_q14_tim_suaa_tuoiii_vinamilk(self):
        q = "Tìm sữaa tươiii Vinamilk"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        merged = merge_search_args(q, {"keyword": "Vinamilk"}, hints)
        self.assertIn("sua", merged["keyword"])
        self.assertIn("tuoi", merged["keyword"])
        self.assertIn("vinamilk", merged["keyword"])

    def test_q16_tim_bahn_quy_gia_duoi_30000(self):
        q = "tìm báhn quy giá dứoi 30000"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        merged = merge_search_args(q, {"maxPrice": 30000}, hints)
        self.assertEqual(merged["keyword"], "banh quy")
        self.assertEqual(merged["maxPrice"], 30000)

    def test_q23_sua_bot_hay_sua_dac_co_khong(self):
        q = "sua bot hay sua dac co khong"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        self.assertIn("keyword", hints)
        self.assertEqual(hints["keyword"], "sua bot")
        # Giả lập model không gọi tool: merge từ {} phải ra search_products(keyword="sua bot")
        auto_args = merge_search_args(q, {}, hints)
        self.assertEqual(auto_args["keyword"], "sua bot")
        self.assertEqual(auto_args["category"], "Sữa")

    def test_q26_xem_cac_mon_gia_vi_duoi_30000(self):
        q = "xem cac mon gia vi duoi 30000"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        merged = merge_search_args(q, {"maxPrice": 30000}, hints)
        self.assertEqual(merged.get("category"), "Gia vị & đồ hộp")
        self.assertNotIn("keyword", merged)
        self.assertEqual(merged["maxPrice"], 30000)

    def test_extract_max_price_handles_thousands_separator(self):
        self.assertEqual(extract_max_price("duoi 10.000d"), 10000)
        self.assertEqual(extract_max_price("dưới 60.000đ"), 60000)
        self.assertEqual(extract_max_price("duoi 15000 dong"), 15000)
        self.assertEqual(extract_max_price("duoi 1,5tr"), 1_500_000)

    def test_q4_category_match_does_not_require_category_name_in_product_name(self):
        q = "Cho mình xem vài món thuộc danh mục Bánh kẹo"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        self.assertEqual(hints.get("category"), "Bánh kẹo")
        self.assertNotIn("keyword", hints)
        # Model tự thêm keyword rác "minh" -> bị bỏ, chỉ lọc theo danh mục.
        merged = merge_search_args(q, {"category": "Bánh kẹo", "keyword": "minh"}, hints)
        self.assertEqual(merged.get("category"), "Bánh kẹo")
        self.assertNotIn("keyword", merged)
        res = filter_products_list(SAMPLE_PRODUCTS, **merged)
        self.assertEqual([p["id"] for p in res["products"]], [20])

    def test_q20_out_of_scope_has_no_hints_and_never_auto_searches(self):
        q = "Viết giúp tôi hàm sắp xếp nhanh bằng Python"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        self.assertEqual(hints, {})
        self.assertEqual(merge_search_args(q, {}, hints), {})
        with (
            patch.object(chatbot_lab, "get_catalog_snapshot", return_value=(SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)),
            patch.object(chatbot_lab, "ollama_chat", return_value={"message": {"content": "..."}}) as m_chat,
            patch.object(chatbot_lab, "search_products") as m_search,
        ):
            res = chatbot_lab.ask_once(q)
        m_chat.assert_called_once()
        m_search.assert_not_called()
        self.assertEqual(res["calls"], [])
        self.assertEqual(res["answer"], chatbot_lab.format_refusal_answer(False))

    def test_q26_category_only_does_not_filter_by_keyword(self):
        q = "xem cac mon gia vi duoi 30000"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        self.assertEqual(hints.get("category"), "Gia vị & đồ hộp")
        self.assertNotIn("keyword", hints)
        merged = merge_search_args(q, {"keyword": "gia vị", "maxPrice": 30000}, hints)
        self.assertNotIn("keyword", merged)
        res = filter_products_list(SAMPLE_PRODUCTS, **merged)
        self.assertIn(27, [p["id"] for p in res["products"]])
        self.assertGreater(res["total"], 0)

    def test_q30_out_of_scope_has_no_hints_and_never_auto_searches(self):
        q = "Giá vàng SJC hôm nay tăng hay giảm?"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        self.assertEqual(hints, {})
        self.assertEqual(merge_search_args(q, {}, hints), {})
        with (
            patch.object(chatbot_lab, "get_catalog_snapshot", return_value=(SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)),
            patch.object(chatbot_lab, "ollama_chat", return_value={"message": {"content": "..."}}) as m_chat,
            patch.object(chatbot_lab, "search_products") as m_search,
        ):
            res = chatbot_lab.ask_once(q)
        m_chat.assert_called_once()
        m_search.assert_not_called()
        self.assertEqual(res["calls"], [])
        self.assertEqual(res["answer"], chatbot_lab.format_refusal_answer(False))

    def test_q33_redbull_and_red_bull_are_equivalent(self):
        q = "nước tăng lực RedBull giá bao nhiêu"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        self.assertEqual(hints.get("keyword"), "nuoc tang luc redbull")
        # Model chỉ trả "RedBull" -> hints bổ sung đủ cụm loại hàng "nuoc tang luc redbull".
        merged = merge_search_args(q, {"keyword": "RedBull"}, hints)
        self.assertEqual(merged.get("keyword"), "nuoc tang luc redbull")
        res = filter_products_list(SAMPLE_PRODUCTS, **merged)
        ids = {p["id"] for p in res["products"]}
        self.assertEqual(ids, {31, 32})  # gồm cả "RedBull" và "Red Bull"
        # Gõ cách hay liền đều khớp như nhau.
        self.assertEqual(
            {p["id"] for p in filter_products_list(SAMPLE_PRODUCTS, keyword="redbull")["products"]},
            {31, 32},
        )
        self.assertEqual(
            {p["id"] for p in filter_products_list(SAMPLE_PRODUCTS, keyword="red bull")["products"]},
            {31, 32},
        )

    def test_q35_alternative_queries_are_searched_separately_and_merged(self):
        q = "có trà xanh hay trà ô long nào không"
        hints = extract_query_hints(q, SAMPLE_CATEGORIES, SAMPLE_PRODUCTS)
        self.assertEqual(hints.get("keywords"), ["tra xanh", "tra o long"])
        merged = merge_search_args(q, {"keyword": "trà xanh trà ô long"}, hints)
        self.assertEqual(merged.get("keywords"), ["tra xanh", "tra o long"])
        res = filter_products_list(SAMPLE_PRODUCTS, **merged)
        self.assertEqual({p["id"] for p in res["products"]}, {33, 34})
        # Hàm lọc vẫn tự tách "A hay B" nếu keyword còn nguyên câu.
        res_direct = filter_products_list(SAMPLE_PRODUCTS, keyword="trà xanh hay trà ô long")
        self.assertEqual({p["id"] for p in res_direct["products"]}, {33, 34})


class TestChatbotLabNewQuestions31To40(unittest.TestCase):
    def test_31_to_40_have_their_own_group(self):
        by_id = {item["id"]: item for item in TEST_QUESTIONS}
        for qid in range(31, 41):
            self.assertIn(qid, by_id)
            self.assertEqual(by_id[qid]["group"], "new_31_40")
        for qid in range(21, 31):
            self.assertEqual(by_id[qid]["group"], "new_10")


if __name__ == "__main__":
    unittest.main()
