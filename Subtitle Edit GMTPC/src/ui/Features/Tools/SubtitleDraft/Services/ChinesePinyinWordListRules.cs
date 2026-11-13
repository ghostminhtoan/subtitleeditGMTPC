#nullable disable
using System;

namespace Nikse.SubtitleEdit.Features.Tools.SubtitleDraft.Services
{
    public static class ChinesePinyinWordListRules
    {
        public const string DefaultRules = @"// --- Nhóm 1: Từ ghép Pinyin thông dụng 2 âm tiết ---
(zuoshou:zuo/shou), (youshou:you/shou), (dadi:da/di), (wozhe:wo/zhe), (zhangwen:zhang/wen), (chule:chu/le), (shifang:shi/fang), (shandian:shan/dian), (shiguang:shi/guang), (congcong:cong/cong), (duihuan:dui/huan), (chengle:cheng/le), (sanqian:san/qian), (bujian:bu/jian), (nianzhe:nian/zhe), (wuzhe:wu/zhe), (meijian:mei/jian), (luoxiale:luo/xia/le), (tanzhi:tan/zhi), (tanzhe:tan/zhe), (wangchuan:wang/chuan), (shuijian:shui/jian), (fannao:fan/nao), (honglian:hong/lian), (tingxie:ting/xie), (zanian:za/nian), (zhizhe:zhi/zhe), (hongxian:hong/xian), (ruyuan:ru/yuan), (qingyuan:qing/yuan), (yueguang:yue/guang), (huacheng:hua/cheng), (linpian:lin/pian), (yunshang:yun/shang), (linjian:lin/jian), (weichen:wei/chen), (muyang:mu/yang), (suoyou:suo/you), (chenshi:chen/shi), (fuxian:fu/xian), (fangxia:fang/xia), (hezhang:he/zhang), (quanbu:quan/bu), (shouhui:shou/hui), (xinjian:xin/jian)

// --- Nhóm 2: Đại từ & Liên từ thông dụng ---
(women:wo/men), (nimen:ni/men), (tamen:ta/men), (zheli:zhe/li), (nali:na/li), (sheishei:shei/shei), (shenme:shen/me), (zenme:zen/me), (duoshao:duo/shao), (suoyi:suo/yi), (yinwei:yin/wei), (danshi:dan/shi), (buguo:bu/guo), (ruguo:ru/guo), (haishi:hai/shi), (huozhe:huo/zhe), (yibian:yi/bian), (yixie:yi/xie), (yidian:yi/dian)

// --- Nhóm 3: Động từ & Tính từ quen thuộc ---
(xihuan:xi/huan), (aiqing:ai/qing), (kuaile:kuai/le), (xingfu:xing/fu), (meili:mei/li), (piaoliang:piao/liang), (mingbai:ming/bai), (zhidao:zhi/dao), (kaishi:kai/shi), (jieshu:jie/shu), (xiangnian:xiang/nian), (wangji:wang/ji), (yuanliang:yuan/liang), (yongbao:yong/bao), (gaosu:gao/su), (huida:hui/da), (kanjian:kan/jian), (tingjian:ting/jian), (wuliao:wu/liao), (juede:jue/de)

// --- Nhóm 4: Thời gian & Không gian ---
(jintian:jin/tian), (mingtian:ming/tian), (zuotian:zuo/tian), (xianzai:xian/zai), (yihou:yi/hou), (yiqian:yi/qian), (shike:shi/ke), (nianhua:nian/hua), (suiyue:sui/yue), (shijie:shi/jie), (tiandi:tian/di), (haiyang:hai/yang), (yuzhou:yu/zhou), (dongtian:dong/tian), (chuntian:chun/tian), (xiatian:xia/tian), (qiutian:qiu/tian)";
    }
}
