// ============================================================================
// [CHỨC NĂNG]: GameText — Thành phần Giao diện Dùng chung
// [MODULE]:    Assets/Script/Core/UI/
// [MÔ TẢ]:     Thành phần xử lý thuộc phân hệ Thành phần Giao diện Dùng chung trong dự án FarmGame.
// ============================================================================
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Presentation-only Vietnamese localization. Item IDs, save keys and object names stay intact.</summary>
public static class GameText
{
    static TMP_FontAsset font;
    public static TMP_FontAsset Font
    {
        get
        {
            if(font!=null)return font;
            font=Resources.Load<TMP_FontAsset>("GameFontVI");
            if(font==null)font=Resources.Load<TMP_FontAsset>("GameFont");
            return font;
        }
    }
    public static UnityEngine.Font NativeFont => Font!=null?Font.sourceFontFile:null;
    public static readonly ITextPreprocessor Processor=new VietnamesePreprocessor();
    static readonly Dictionary<string,string> Words=new(System.StringComparer.OrdinalIgnoreCase)
    {
        {"Wood","Gỗ"},{"Copper","Đồng"},{"Silver","Bạc"},{"Gold","Vàng"},{"Diamond","Kim cương"},{"Crimson","Hồng ngọc"},
        {"Sword","Kiếm"},{"Dagger","Dao găm"},{"Pickaxe","Cuốc chim"},{"Axe","Rìu"},{"Hoe","Cuốc"},{"Shovel","Xẻng"},{"Scythe","Liềm"},
        {"Ore","Quặng"},{"Iron","Sắt"},{"Stone","Đá"},{"Coal","Than"},{"Physical","Vật lý"},
        {"Dungeon","Hầm mỏ"},{"Inventory","Túi đồ"},{"Hotbar","Thanh nhanh"},{"NPC","Nhân vật"},
        {"HP","Máu"},{"EP","Thể lực"},{"Energy","Thể lực"},{"DMG","Sát thương"},{"Damage","Sát thương"},{"CRIT","Chí mạng"},
        {"EXP","KN"},{"LV","Cấp"},{"Level","Cấp"},{"Floor","Tầng"},{"Easy","Dễ"},{"Hard","Khó"},{"Nightmare","Ác mộng"},
        {"Buy","Mua"},{"Sell","Bán"},{"Close","Đóng"},{"Confirm","Xác nhận"},{"Cancel","Hủy"},{"Exit","Thoát"},
        {"Craft","Chế tạo"},{"Upgrade","Nâng cấp"},{"Elevator","Thang máy"},{"Ascend","Lên tầng"},{"Finish","Hoàn thành"},
        {"Health","Máu"},{"Game","Trò chơi"},{"Space","Phím cách"},{"Shop","Cửa hàng"},{"Farmer","Nông dân"},
        {"Carrot","Cà rốt"},{"Carrots","Cà rốt"},{"Seed","Hạt giống"},{"Seeds","Hạt giống"},{"Wheat","Lúa mì"},{"Beetroot","Củ dền"},
        {"Cabbage","Bắp cải"},{"Cauliflower","Súp lơ trắng"},{"Kale","Cải xoăn"},{"Parsnip","Củ cải vàng"},{"Potato","Khoai tây"},
        {"Pumpkin","Bí ngô"},{"Radish","Củ cải đỏ"},{"Sunflower","Hoa hướng dương"},
        {"Critical","Chí mạng"},{"Attack","Tấn công"},{"Knockback","Đẩy lùi"},{"Range","Tầm"},
        {"salad","Rau trộn"},{"kimchi","Cải muối"},{"sauerkraut","Cải muối chua"}
    };
    static readonly KeyValuePair<string,string>[] EnReplacements=
    {
        new("NHẬT KÝ NÔNG TRẠI","FARM JOURNAL"),new("HƯỚNG DẪN CHƠI","GAME GUIDE"),
        new("BẢN ĐỒ","MAP"),new("LÊN CẤP!","LEVEL UP!"),new("GIỜ","TIME"),new("NGÀY","DAY"),
        new("Ngày ","Day "),new(" Xu"," G"),new("Trống","Empty"),new("Ô ","Slot "),
        new("Cây lớn nhanh +20%","Fast Growth +20%"),new("Tăng trưởng bình thường","Normal Growth"),
        new("Có thể thu hoạch ngay","Ready to harvest"),new("Thợ rèn","Blacksmith"),
        new("Giao dịch","Trading"),new("Lịch","Calendar")
    };
    static readonly KeyValuePair<string,string>[] Phrases=
    {
        new("THO REN - SNOWHEX","THỢ RÈN"),new("Trang bi SnowHex","Trang bị"),new("Cuoc SnowHex","Cuốc"),
        new("GIAO DICH NHAN VAT","GIAO DỊCH"),new("GIAO DICH NPC","GIAO DỊCH"),
        new("Da hang / Cave Stone","Đá hang"),new("Da hang / Cave Da","Đá hang"),
        new("Kiem tap su / Rusty Sword","Kiếm tập sự"),new("Kiem tap su / Rusty Kiem","Kiếm tập sự"),
        new("Deep Mine Sword","Kiếm hầm mỏ"),new("Deep Mine Kiem","Kiếm hầm mỏ"),
        new("Brittle Stone from THE DEEP MINE.","Đá dễ vỡ trong hầm mỏ."),new("Brittle Da from HAM MO.","Đá dễ vỡ trong hầm mỏ."),
        new("Normal attacks cost no Energy.","Đòn đánh thường không tốn thể lực."),new("Normal attacks cost no The luc.","Đòn đánh thường không tốn thể lực."),
        new("Left click","Chuột trái"),new("Short range","Tầm ngắn"),
        new("THE DEEP MINE / HAM MO","HẦM MỎ"),new("HAM MO / THE DEEP MINE","HẦM MỎ"),
        new("THANG LEN / LEAVE THE MINE","THANG LÊN"),new("VE NONG TRAI / EXIT","VỀ NÔNG TRẠI"),
        new("LEN TANG TRUOC / ASCEND","LÊN TẦNG TRƯỚC"),new("KHO BAU / TREASURE FOUND","KHO BÁU"),
        new("THANG MAY / ELEVATOR","THANG MÁY"),new("DONG / CLOSE","ĐÓNG"),
        new("Tui do day / Inventory full","Túi đồ đầy"),new("Khong luu duoc - thu lai / Save failed; reward retained","Không lưu được - thử lại; phần thưởng được giữ lại"),
        new("Returning to safety...","Đang đưa bạn về nông trại..."),new("RED TREASURE SANCTUARY","KHU KHO BÁU ĐỎ"),
        new("THE DEEP MINE","HẦM MỎ"),new("VERY HARD","RẤT KHÓ"),new("VERY_HARD","RẤT KHÓ"),
        new("Already claimed","Đã nhận"),new("Currency limit","Đạt giới hạn tiền"),new("Save failed:","Lưu thất bại:"),
        new("New Text",""),new("Watering Can","Bình tưới nước"),new("No item","Ô trống")
    };
    static readonly Dictionary<string,string> PhraseMap=BuildPhraseMap();
    static readonly Regex PhraseTokens=new(string.Join("|",System.Array.ConvertAll(Phrases,p=>Regex.Escape(p.Key))),RegexOptions.Compiled|RegexOptions.IgnoreCase);
    static readonly Regex Tokens=new(@"<[^>]*>|[A-Za-z][A-Za-z_]*",RegexOptions.Compiled);
    static Dictionary<string,string> BuildPhraseMap(){var map=new Dictionary<string,string>(System.StringComparer.OrdinalIgnoreCase);foreach(var p in Phrases)map[p.Key]=p.Value;return map;}
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()=>font=null;
    public static string Format(string value)
    {
        if(string.IsNullOrEmpty(value))return value??"";
        if(FarmGame.MenuSystem.LocalizationManager.CurrentLanguage==FarmGame.MenuSystem.GameLanguage.English)
        {
            string en=value;
            foreach(var pair in EnReplacements)
                if(en.IndexOf(pair.Key,System.StringComparison.OrdinalIgnoreCase)>=0)
                    en=Regex.Replace(en,Regex.Escape(pair.Key),pair.Value,RegexOptions.IgnoreCase);
            return en;
        }
        bool hasDiacriticFont=Font!=null&&Font.name=="GameFontVI";
        string text;
        if(hasDiacriticFont)
        {
            text=value.Replace('\u00a0',' ');
        }
        else
        {
            var normalized=value.Normalize(NormalizationForm.FormD);
            var output=new StringBuilder(normalized.Length);
            foreach(char c in normalized)
            {
                if(CharUnicodeInfo.GetUnicodeCategory(c)==UnicodeCategory.NonSpacingMark)continue;
                switch(c)
                {
                    case '\u0111':output.Append('d');break;case '\u0110':output.Append('D');break;
                    case '\u2013':case '\u2014':output.Append('-');break;
                    case '\u2192':output.Append("->");break;case '\u2190':output.Append("<-");break;case '\u2193':output.Append('v');break;case '\u2191':output.Append('^');break;
                    case '\u00d7':output.Append('x');break;case '\u00b7':case '\u2022':output.Append('-');break;
                    case '\u2018':case '\u2019':output.Append('\'');break;case '\u201c':case '\u201d':output.Append('"');break;
                    case '\u2026':output.Append("...");break;case '\u00a0':output.Append(' ');break;
                    default:if(c<=127)output.Append(c);break;
                }
            }
            text=output.ToString();
        }
        text=PhraseTokens.Replace(text,m=>PhraseMap[m.Value]);
        return Tokens.Replace(text,TranslateWord);
    }
    static string TranslateWord(Match match)
    {
        string value=match.Value;
        // Lowercase "ep" is a Vietnamese verb; only the uppercase stat abbreviation means energy.
        if(value[0]=='<'||(value.Equals("ep",System.StringComparison.OrdinalIgnoreCase)&&value!="EP")||!Words.TryGetValue(value,out var translated))return value;
        if(value==value.ToUpperInvariant())return translated.ToUpperInvariant();
        return char.IsLower(value[0])?translated.ToLowerInvariant():translated;
    }
    /// <summary>Font-only binding also repairs a stale atlas/material without changing text or layout.</summary>
    public static void ApplyFont(TMP_Text text)
    {
        if(text==null||Font==null)return;
        if(text.font!=Font)text.font=Font;
        var material=text.fontSharedMaterial;
        if(material!=null&&material.mainTexture!=null)
            foreach(var atlas in Font.atlasTextures)if(atlas==material.mainTexture)return;
        text.fontSharedMaterial=Font.material;
    }
    public static void Apply(TMP_Text text)
    {
        if(text==null)return;
        if(text.overflowMode==TextOverflowModes.Ellipsis)text.overflowMode=TextOverflowModes.Truncate;
        ApplyFont(text);
        text.textPreprocessor=Processor;
        if(text.GetComponent<GameTextStyle>()==null)text.gameObject.AddComponent<GameTextStyle>();
    }
    public static void Apply(UnityEngine.UI.Text text)
    {
        if(text==null)return;
        if(NativeFont!=null)text.font=NativeFont;
        text.text=Format(text.text);
        if(text.GetComponent<GameTextStyle>()==null)text.gameObject.AddComponent<GameTextStyle>();
    }
    sealed class VietnamesePreprocessor:ITextPreprocessor
    {
        public string PreprocessText(string text)=>Format(text);
    }
}
