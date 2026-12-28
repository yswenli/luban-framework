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
*命名空间：LuBan.XTestProject
*文件名： RedisUnitTest
*版本号： V1.0.0.0
*唯一标识：新建
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/6/2
*描述：LuBan.Redis 单元测试示例
*
*=================================================
*修改标记
*修改时间：2026/6/2
*修改人： yswenli
*版本号： V1.0.0.0
*描述：LuBan.Redis 单元测试示例
*
*****************************************************************************/
using System.Diagnostics;
using LuBan.Redis;
using LuBan.Redis.Core;
using LuBan.Redis.Exceptions;
using LuBan.Redis.Interfaces;
using LuBan.Redis.Models;
using LuBan.XTestProject.Models;

namespace LuBan.XTestProject;

/// <summary>
/// Redis 单元测试
/// 测试 LuBan.Redis 的各种功能：缓存、队列、发布订阅、分布式锁等
/// 注意：需要 Redis 服务器运行才能执行这些测试
/// </summary>
[TestClass]
public class RedisUnitTest
{
    private LuBanRedis _redis = null!;

    [TestInitialize]
    public void Initialize()
    {
        // 初始化 Redis 客户端（单例模式）
        _redis = LuBanRedis.Instance;
    }

    #region 基本缓存操作测试



    #endregion

    #region RedisCache 测试





    #endregion

    #region RedisQueue 测试



    #endregion

    #region 发布订阅测试



    #endregion

    #region 分布式锁测试








    #endregion

    #region 综合测试


    #endregion

    #region 性能优化版本测试






    #endregion
}
