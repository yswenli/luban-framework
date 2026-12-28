/****************************************************************************
  _           ____                ______                     __          __        _
 | |         |  _ \              |  ____|                    \ \        / /       | |
 | |    _   _| |_) | __ _ _ __   | |__ _ __ __ _ _ __ ___   __\ \  /\  / /__  _ __| | __
 | |   | | | |  _ < / _` | '_ \  |  __| '__/ _` | '_ ` _ \ / _ \ \/  \/ / _ \| '__| |/ /
 | |___| |_| | |_) | (_| | | | |_| |  | | | (_| | | | | | |  __/\  /\  / (_) | |  |   <
 |______\__,_|____/ \__,_|_| |_(_)_|  |_|  \__,_|_| |_| |_|\___| \/  \/ \___/|_|  |_|\_\
*Copyright @ yswenli All Rights Reserved.
*CLR版本： .net10.0
*机器名称：WALLE
*Author：yswenli
*命名空间：LuBan.TestProject1
*文件名： WechatCorpUnitTest
*版本号： V1.0.0.0
*唯一标识：edae907c-e392-45e8-b000-932932cf2901
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2024/8/2 11:54:19
*描述：企业微信单元测试
*
*=================================================
*修改标记
*修改时间：2024/8/2 11:54:19
*修改人： yswenli
*版本号： V1.0.0.0
*描述：企业微信单元测试
*
*****************************************************************************/
using LuBan.Wechat;
using LuBan.Wechat.Models;

using SKIT.FlurlHttpClient.Wechat.Work.Events;

namespace LuBan.TestProject1
{

    /// <summary>
    /// 企业微信单元测试
    /// </summary>
    [TestClass]
    public class WechatCorpUnitTest
    {
        WechatCorpClient _wechatWorkClient;
        WechatCorpCallBackCall _WechatCorpCallBackCall;

        /// <summary>
        /// 初始化
        /// </summary>
        [TestInitialize]
        public void Init()
        {
            _wechatWorkClient = (WechatCorpClient)WechatClientFactory.Create(EnumWechatType.Corp);
            _WechatCorpCallBackCall = new WechatCorpCallBackCall(_wechatWorkClient);
        }



    }
}
