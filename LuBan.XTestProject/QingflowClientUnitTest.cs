/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ YSWenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*Author：yswenli
*命名空间：LuBan.XTestProject
*文件名： QingflowClientUnitTest
*版本号： V1.0.0.0
*唯一标识：5ff99c39-3531-4a48-9bcb-404d9515c9cf
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2024/12/24 9:54:12
*描述：轻流客户端单元测试
*
*=================================================
*修改标记
*修改时间：2024/12/24 9:54:12
*修改人： yswenli
*版本号： V1.0.0.0
*描述：轻流客户端单元测试
*
*****************************************************************************/
using LuBan.Common;
using LuBan.Qingflow;
using LuBan.Qingflow.Models;

using System.Diagnostics;

namespace LuBan.XTestProject;

/// <summary>
/// 轻流客户端单元测试
/// </summary>
[TestClass]
public class QingflowClientUnitTest
{











    /// <summary>
    /// 测试删除贝莫苏拜申领科研用药数据，
    /// https://cloud.gaing.cn/index/navigation/9473/tagId/2037790/app/cf8d9120/view/aa00d1f0
    /// </summary>
    [TestMethod]
    public void TestMethod10()
    {
        try
        {
            var input = new DeleteAppDataInput()
            {
                AppId = "YOUR_APP_ID",
                AppDataId = 186704860
            };

            var result = OpenApiClient.Instance.DeleteAppDataAsync(input).Result;

            Assert.IsNotNull(result);
        }
        catch (Exception)
        {
            Debugger.Break();
        }
    }


    /// <summary>
    /// 测试获取用户信息,
    /// https://exiao.yuque.com/ixwxsb/cqfg2y/firpyap0k0fgyk7w
    /// </summary>
    [TestMethod]
    public void TestMethod11()
    {
        try
        {
            var userId = "YOUR_USER_ID";

            var result = OpenApiClient.Instance.GetUserAsync(userId).Result;

            Assert.IsNotNull(result);
        }
        catch (Exception)
        {
            Debugger.Break();
        }
    }



    /// <summary>
    /// 贝莫苏拜
    /// </summary>
    /// <returns></returns>
    [TestMethod]
    public async Task TestMethodAsync12()
    {
        try
        {
            Stopwatch sp = Stopwatch.StartNew();

            var options = NacosConfigUtil.Read<QingflowOptions>();
            var openApiClient = new OpenApiClient(options);
            var result = await OpenApiClient.Instance.GetModelByIdCardAsync<PatientFlow>(new GetAppDataByIdCardInput()
            {
                AppId = "YOUR_APP_ID",
                IdCardQueId = 103011938,
                PatientIdCard = "000000000000000000"
            });

            var ss = sp.ElapsedMilliseconds;

            sp.Stop();

            Assert.IsNotNull(result);
        }
        catch (Exception)
        {
            Debugger.Break();
        }
    }

    #region 助景达




    /// <summary>
    /// 测试获取轻流景助达项目报表数据,
    /// https://exiao.yuque.com/ixwxsb/cqfg2y/wyokz56ootk13hpm
    /// </summary>
    [TestMethod]
    public void TestMethod12()
    {
        try
        {
            var options = NacosConfigUtil.Read<QingflowOptions>("EntinostatOptions");
            var openApiClient = new OpenApiClient(options);
            //领药总明细
            var result = openApiClient.GetChartDataAsync(new GetChartDataListInput()
            {
                // ⚠ 安全提示：此处的 YOUR_CHART_KEY 为占位符，请勿替换为真实凭据后提交。
            // 真实凭据请通过环境变量读取，或配置在 appsettings.json 并确保该文件不被提交。
                ChartKey = "YOUR_CHART_KEY",
                Filter = new ChartDataListInputFilter()
                {
                    PageNum = 1,
                    PageSize = 10,
                    //QueryKey = "天津太平振华大药房"
                },
                AccurateQuery = new List<ChartDataListInputAccurateQuery>()
                {
                     new ChartDataListInputAccurateQuery()
                     {
                          QueId=2,
                          SearchKey="2025-03-01~2025-03-31"
                     }
                }
            }).Result;

            Assert.IsNotNull(result);
        }
        catch (Exception)
        {
            Debugger.Break();
        }
    }

    /// <summary>
    /// 测试获取轻流景助达项目报表数据,
    /// https://exiao.yuque.com/ixwxsb/cqfg2y/wyokz56ootk13hpm
    /// </summary>
    [TestMethod]
    public void TestMethod13()
    {
        try
        {
            var options = NacosConfigUtil.Read<QingflowOptions>("EntinostatOptions");
            var openApiClient = new OpenApiClient(options);
            //领药总明细
            var result = openApiClient.GetChartDataByDatetimeAsync(new ChartDataByDatetimeInput()
            {
                // ⚠ 安全提示：此处的 YOUR_CHART_KEY 为占位符，请勿替换为真实凭据后提交。
            // 真实凭据请通过环境变量读取，或配置在 appsettings.json 并确保该文件不被提交。
                ChartKey = "YOUR_CHART_KEY",
                PageNum = 1,
                PageSize = 2,
                IsAll = true,
                QueId = 103015411,
                StartTime = DateTime.Parse("2025-03-01"),
                EndTime = DateTime.Parse("2025-03-31")

            }).Result;

            Assert.IsNotNull(result);
        }
        catch (Exception)
        {
            Debugger.Break();
        }
    }


    #endregion


    /// <summary>
    /// 患者流程
    /// </summary>
    public class PatientFlow : IAppData
    {
        /// <summary>
        /// 当前节点流程状态
        /// </summary>
        [PropertyTitle("当前流程状态")]
        public string FlowStatus { get; set; }

        /// <summary>
        /// 更新时间
        /// </summary>
        [PropertyTitle("更新时间")]
        public string FlowStatusDatetimeStr { get; set; }

        /// <summary>
        /// 流程状态更新时间
        /// </summary>
        [PropertyTitle("更新时间")]
        public DateTime? FlowStatusDatetime
        {
            //get
            //{
            //    if (FlowStatusDatetimeStr.IsNullOrEmpty()) return null;
            //    if (DateTime.TryParse(FlowStatusDatetimeStr, out DateTime dt))
            //    {
            //        return dt;
            //    }
            //    return null;
            //}
            get; set;
        }

        /// <summary>
        /// 申请编号,
        /// 首次或管理中有
        /// </summary>
        [PropertyTitle("申请编号")]
        public string? ApplyCode { get; set; }

        /// <summary>
        /// 在组情况
        /// </summary>
        [PropertyTitle("流程状态")]
        public string? InGroup { get; set; }

        /// <summary>
        /// 申请轮次，随访轮次
        /// </summary>
        [PropertyTitle("申请轮次")]
        public int? Rounts { get; set; }
        /// <summary>
        /// 本次领药周期数,随访领药次数
        /// </summary>
        [PropertyTitle("本次领药周期数")]
        public int? ReceiveMedicineTimes { get; set; }

        /// <summary>
        /// 身份证
        /// </summary>
        [PropertyTitle("身份证")]
        [PropertyTitle("身份证号")]
        public string? PatientIdCard { get; set; }

        /// <summary>
        /// 身份证号（脱敏）
        /// </summary>
        [PropertyTitle("身份证号（脱敏）")]
        public string? PatientEIdCard { get; set; }
        public int? AppDataId { get; set; }
    }


    /// <summary>
    /// 测试卓然舒畅
    /// </summary>
    [TestMethod]
    public void TestMethod15()
    {
        try
        {
            //_ = OpenApiClient.Instance;
            var options = NacosConfigUtil.Read<QingflowOptions>("ZhuoRanShuChangOptions");
            var openApiClient = new OpenApiClient(options);
            //领药总明细
            var result = openApiClient.GetChartDataByDatetimeAsync(new ChartDataByDatetimeInput()
            {
                // ⚠ 安全提示：此处的 YOUR_CHART_KEY 为占位符，请勿替换为真实凭据后提交。
            // 真实凭据请通过环境变量读取，或配置在 appsettings.json 并确保该文件不被提交。
                ChartKey = "YOUR_CHART_KEY",
                PageNum = 1,
                PageSize = 2,
                IsAll = true,
                QueId = 103015411,
                StartTime = DateTime.Parse("2025-03-01"),
                EndTime = DateTime.Parse("2025-03-31")
            }).Result;

            Assert.IsNotNull(result);
        }
        catch (Exception)
        {
            Debugger.Break();
        }
    }


    /// <summary>
    /// 测试卓然舒畅，获取表格数据
    /// </summary>
    [TestMethod]
    public void TestMethod16()
    {
        try
        {
            //_ = OpenApiClient.Instance;
            var options = NacosConfigUtil.Read<QingflowOptions>("ZhuoRanShuChangOptions");
            var openApiClient = new OpenApiClient(options);

            //获取表格数据
            var input = new GetTableDataListInput()
            {
                AppId = "YOUR_APP_ID",
                PageIndex = 1,
                PageSize = 100,
                QueryKey = "郑州",
                Queries =
              [
                  new AppDataQuery()
                    {
                         QueId = 103024271, //盘点月份 2025-06-01
                         QueType = 4,
                         MinValue ="2025-06-01",
                         MaxValue = "2025-07-01"
                    },
                    new AppDataQuery()
                    {
                         QueId = 103023481, //项目发药点名称
                         QueType = 19,
                         SearchKey = "郑州"
                    }
              ],
                QueTitleOfTable = "实际盘库数量"
            };
            var result = openApiClient.GetModelListForTabletAsync<ActualInventoryItem>(input, (q) => q.QueTitle == "盘点日期" && q.Values != null && q.Values.Any(v => StringUtil.IsNotNullOrEmpty(v.Value))).GetAwaiter().GetResult();

            Assert.IsNotNull(result);
        }
        catch (Exception)
        {
            Debugger.Break();
        }
    }

    /// <summary>
    /// 测试卓然舒畅，从轻流中获取数据和表格数据
    /// </summary>
    [TestMethod]
    public void TestMethod17()
    {
        try
        {
            //_ = OpenApiClient.Instance;
            var options = NacosConfigUtil.Read<QingflowOptions>("ZhuoRanShuChangOptions");
            var openApiClient = new OpenApiClient(options);

            var input = new GetTableDataListInput()
            {
                AppId = "YOUR_APP_ID",
                PageIndex = 1,
                PageSize = 100,
                QueryKey = "郑州",
                Queries =
               [
                   new AppDataQuery()
                    {
                         QueId = 103024271, //盘点月份 2025-06-01
                         QueType = 4,
                         MinValue ="2025-06-01",
                         MaxValue = "2025-07-01"
                    },
                    new AppDataQuery()
                    {
                         QueId = 103023481, //项目发药点名称
                         QueType = 19,
                         SearchKey = "郑州"
                    }
               ],
                QueTitleOfTable = "实际盘库数量"
            };

            //获取表格数据
            var result = openApiClient.GetModelListWithTableDataAsync<ActualInventory, ActualInventoryItem>(input, (q) => q.QueTitle == "盘点日期" && q.Values != null && q.Values.Any(v => StringUtil.IsNotNullOrEmpty(v.Value))).GetAwaiter().GetResult();

            Assert.IsNotNull(result);
        }
        catch (Exception)
        {
            Debugger.Break();
        }
    }
}



/// <summary>
/// 该隐轻流项目患者表
/// </summary>
public class BusQPatient : IAppData
{
    /// <summary>
    /// 项目名称
    /// </summary>
    public string ProjectName { get; set; }

    /// <summary>
    /// 申请人轻流id
    /// </summary>
    [PropertyTitle("申请人")]
    public string? Applicant { get; set; }
    /// <summary>
    /// 注册登记编号,
    /// 注册通过时生成
    /// </summary>
    [PropertyTitle("申请编号")]
    public string? ApplyCode { get; set; }
    /// <summary>
    /// 注册时间
    /// </summary>
    [PropertyTitle("申请时间")]
    public DateTime RegistDate { get; set; }
    /// <summary>
    /// 患者姓名
    /// </summary>
    [PropertyTitle("姓名")]
    public string PatientName { get; set; }
    /// <summary>
    /// 身份证
    /// </summary>
    [PropertyTitle("身份证")]
    [PropertyTitle("身份证号")]
    public string PatientIdCard { get; set; }

    /// <summary>
    /// 脱敏患者姓名
    /// </summary>
    [PropertyTitle("姓名（脱敏）")]
    public string PatientEName { get; set; }

    /// <summary>
    /// 脱敏身份证
    /// </summary>
    [PropertyTitle("身份证号（脱敏）")]
    public string PatientEIdCard { get; set; }
    /// <summary>
    /// 注册状态
    /// </summary>
    [PropertyTitle("当前流程状态")]
    public string RegistStatus { get; set; }

    /// <summary>
    /// 是否入组
    /// </summary>
    public bool? IsInGroup { get; set; }


    /// <summary>
    /// 轻流数据id
    /// </summary>
    public int? AppDataId { get; set; }

    /// <summary>
    /// 申请人是否错误
    /// </summary>

    public bool ApplicantIsError { get; set; } = false;


    /// <summary>
    /// 获取脱敏患者姓名
    /// </summary>
    /// <param name="patientName"></param>
    /// <returns></returns>
    public static string GetPatientEName(string patientName)
    {
        if (StringUtil.IsNullOrEmpty(patientName))
        {
            return patientName;
        }
        if (patientName.Length == 2)
        {
            var regex = new System.Text.RegularExpressions.Regex(@"^(.)(.*)");
            return regex.Replace(patientName, "$1*");
        }
        if (patientName.Length == 3)
        {
            var regex = new System.Text.RegularExpressions.Regex(@"^(.)(.)(.*)");
            return regex.Replace(patientName, "$1*$3");
        }
        if (patientName.Length == 4)
        {
            var regex = new System.Text.RegularExpressions.Regex(@"^(.)(.)(.)(.*)");
            return regex.Replace(patientName, "$1**$4");
        }
        if (patientName.Length > 4)
        {
            var first = patientName.Substring(0, 1);
            var last = patientName.Substring(patientName.Length - 1, 1);
            return first + "*".PadLeft(patientName.Length - 2, '*') + last;
        }
        else
        {
            var regex = new System.Text.RegularExpressions.Regex(@"(.)(.*)");
            return regex.Replace(patientName, "$1*");
        }
    }
    /// <summary>
    /// 获取脱敏患者身份证
    /// </summary>
    /// <param name="patientIdCard"></param>
    /// <returns></returns>
    public static string GetPatientEIdCard(string patientIdCard)
    {
        var regex = new System.Text.RegularExpressions.Regex(@"^(\d{6})\d{8}(\d{3}[0-9X])$");
        return regex.Replace(patientIdCard, "$1*********$2");
    }

    /// <summary>
    /// 入组时间
    /// </summary>
    [PropertyTitle("入组时间")]
    public DateTime? InGroupTime { get; set; }

    /// <summary>
    /// 申请轮次
    /// </summary>
    [PropertyTitle("申请轮次")]
    public int? ApplyRound { get; set; }

    /// <summary>
    /// 本周期允许领药次数
    /// </summary>
    [PropertyTitle("本周期允许领药次数")]
    public int? AllowReceiveMedicineTimes { get; set; }

    /// <summary>
    /// 是否为最后一次领药
    /// </summary>
    [PropertyTitle("是否为最后一次领药")]
    public bool? IsLastReceiveMedicine { get; set; }

    #region 贝莫苏拜相关字段

    /// <summary>
    /// 第二年度方案是否为2+16
    /// </summary>
    [PropertyTitle("第二年度方案是否为2+16")]
    public string? SecondYearSetting { get; set; }

    /// <summary>
    /// 贝莫苏拜后续随访中最大次数
    /// </summary>
    public int BenmelstobarMaxTimes { get; set; } = 0;

    /// <summary>
    /// 是否为特殊方案及再入组患者
    /// </summary>
    [PropertyTitle("是否为特殊方案及再入组患者")]
    public string? IsSpecialSchemePatient { get; set; }

    /// <summary>
    /// 特殊方案及再入组开始轮次
    /// </summary>
    [PropertyTitle("特殊方案及再入组开始轮次")]
    public int? SpecialSchemeStartRound { get; set; }

    /// <summary>
    /// 特殊方案及再入组领药开始次数
    /// </summary>
    [PropertyTitle("特殊方案及再入组领药开始次数")]
    public int? SpecialSchemeStartReceiveMedicineTimes { get; set; }

    #endregion


}



public class ActualInventory
{
    /// <summary>
    /// 项目发药点名称
    /// </summary>
    [PropertyTitle("项目发药点名称")]
    public string City { get; set; }
    /// <summary>
    /// 批号
    /// </summary>
    [PropertyTitle("盘点月份")]
    public string Month { get; set; }

    /// <summary>
    /// 药品名称
    /// </summary>
    [PropertyTitle("药品名称")]
    public string Name { get; set; }


}





public class ActualInventoryItem
{
    /// <summary>
    /// 批号
    /// </summary>
    [PropertyTitle("批号")]
    public string BatchNumber { get; set; }

    /// <summary>
    /// 实际库存数量
    /// </summary>
    [PropertyTitle("该批号剩余数量")]
    public int Quantity { get; set; }
}
