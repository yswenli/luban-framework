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
*公司名称：yswenli
*命名空间：LuBan.XTestProject
*文件名： BaseRepositoryUnitTest.cs
*版本号： V1.0.0.0
*唯一标识：2dcacc16-65f1-47c0-8795-984d35e2aa09
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/13 12:05:29
*描述：BaseRepositoryUnitTest 类
*
*=================================================
*修改标记
*修改时间：2026/7/13 12:05:29
*修改人： yswenli
*版本号： V1.0.0.0
*描述：BaseRepositoryUnitTest 类
*
*****************************************************************************/

using LuBan.Orm;
using LuBan.Orm.Entities;
using System.Collections.Concurrent;
using System.Diagnostics;

namespace LuBan.XTestProject
{
    [TestClass]
    /// <summary>
/// BaseRepositoryUnitTest 单元测试类
/// </summary>
    public class BaseRepositoryUnitTest
    {
        [TestInitialize]
        public void Init()
        {
            LuBanOrm.Init();
        }


        [TestMethod]
        public void TestGetProviderReturnsNewInstanceEachCall()
        {
            var provider1 = LuBanOrm.GetProvider<DbUser>(LuBanOrmConst.MainConfigId);
            var provider2 = LuBanOrm.GetProvider<DbUser>(LuBanOrmConst.MainConfigId);
            Assert.AreNotSame(provider1, provider2, "GetProvider should return a new instance each call");
        }





        [TestMethod]
        public void TestRepositoryContextIsSetCorrectly()
        {
            var repo = new BaseRepository<DbUser>();
            Assert.IsNotNull(repo.Context);
            Assert.IsNotNull(repo.AsSugarClient());
        }

        [TestMethod]
        public void TestSqlSugarScopeSingletonBehavior()
        {
            var scope1 = LuBanOrm.SqlSugarScope;
            var scope2 = LuBanOrm.SqlSugarScope;

            Assert.AreSame(scope1, scope2, "SqlSugarScope should be singleton");
        }




    }
}
