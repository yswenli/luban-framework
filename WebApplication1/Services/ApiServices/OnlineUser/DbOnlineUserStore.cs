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
*命名空间：WebApplication1.Services.ApiServices.OnlineUser
*文件名： DbOnlineUserStore.cs
*版本号： V1.0.0.0
*唯一标识：79957c02-eb04-46ab-a819-57eeba20ae68
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/13 12:05:30
*描述：DbOnlineUserStore 类
*
*=================================================
*修改标记
*修改时间：2026/12/31 11:05:00
*修改人： yswenli
*版本号： V1.0.0.0
*描述：更新分支绕过 SqlSugar 全局更新过滤器，恢复并刷新已软删除的在线会话行
*
*****************************************************************************/

using Yitter.IdGenerator;

namespace WebApplication1.Services.ApiServices.OnlineUser;

/// <summary>
/// 数据库在线用户存储
/// </summary>
[Injection(Pattern = EnumInjectionPatterns.SelfWithFirstInterface)]
public class DbOnlineUserStore : IOnlineUserStore, ISingleton
{
    private readonly int _expireSeconds;

    /// <summary>
    /// 数据库在线用户存储
    /// </summary>
    public DbOnlineUserStore()
    {
        _expireSeconds = HostingOptions.Default.AppOptions.JwtAuthConfig?.AccessExpiration ?? 7200;
    }

    private static BaseRepository<DbOnlineUser> GetRepository(long tenantId)
    {
        return new BaseRepository<DbOnlineUser>(tenantId);
    }

    /// <summary>
    /// 写入或覆盖会话
    /// </summary>
    public async Task WriteAsync(OnlineUserSession session)
    {
        var rep = GetRepository(session.TenantId);
        var now = DateTime.UtcNow;

        // 使用 ClearFilter 查询，避免软删除记录被过滤导致唯一索引冲突
        var onlineUser = await rep.AsQueryable().ClearFilter()
            .Where(q => q.UserId == session.UserId && q.TenantId == session.TenantId)
            .FirstAsync();

        if (onlineUser == null)
        {
            var entity = new DbOnlineUser
            {
                Id = YitIdHelper.NextId(),
                UserId = session.UserId,
                TenantId = session.TenantId,
                UserName = session.UserName,
                LoginTime = session.LoginTime,
                LastActiveTime = now,
                Ip = session.Ip,
                Device = session.Device
            };
            await rep.InsertAsync(entity);
        }
        else
        {
            // SqlSugar 开启了 IsAutoUpdateQueryFilter，更新会自动追加 is_delete = 0，
            // 命中不了已软删除的历史会话行（0 行受影响且不报错），这里直接带条件更新并恢复 is_delete
            await rep.Context.Ado.ExecuteCommandAsync(
                "UPDATE db_online_user SET user_name=@UserName, login_time=@LoginTime, last_active_time=@LastActiveTime, ip=@Ip, device=@Device, is_delete=0 WHERE user_id=@UserId AND tenant_id=@TenantId",
                new
                {
                    UserName = session.UserName,
                    LoginTime = session.LoginTime,
                    LastActiveTime = now,
                    Ip = session.Ip,
                    Device = session.Device,
                    session.UserId,
                    session.TenantId
                });
        }
    }

    /// <summary>
    /// 读取会话
    /// </summary>
    public async Task<OnlineUserSession?> ReadAsync(long tenantId, long userId)
    {
        var rep = GetRepository(tenantId);
        var entity = await rep.Where(q => q.IsDelete == false && q.UserId == userId).FirstAsync();
        if (entity == null) return null;
        if (entity.LastActiveTime.AddSeconds(_expireSeconds) < DateTime.UtcNow) return null;
        return ToSession(entity);
    }

    /// <summary>
    /// 刷新最后活跃时间
    /// </summary>
    public async Task RefreshAsync(long tenantId, long userId)
    {
        var rep = GetRepository(tenantId);
        await rep.AsUpdateable()
            .SetColumns(q => new DbOnlineUser { LastActiveTime = DateTime.UtcNow })
            .Where(q => q.IsDelete == false && q.UserId == userId)
            .ExecuteCommandAsync();
    }

    /// <summary>
    /// 移除会话
    /// </summary>
    public async Task RemoveAsync(long tenantId, long userId)
    {
        var rep = GetRepository(tenantId);
        await rep.DeleteAsync(q => q.UserId == userId);
    }

    /// <summary>
    /// 分页查询
    /// </summary>
    public async Task<PagedList<OnlineUserSession>> PageAsync(int page, int pageSize, long? tenantId, string? userName = null)
    {
        var sessions = new List<OnlineUserSession>();
        var expireTime = DateTime.UtcNow.AddSeconds(-_expireSeconds);

        if (tenantId.HasValue)
        {
            var rep = GetRepository(tenantId.Value);
            var query = rep.AsQueryable().Where(q => q.IsDelete == false && q.LastActiveTime >= expireTime);
            if (!string.IsNullOrWhiteSpace(userName))
            {
                query = query.Where(q => q.UserName != null && q.UserName.Contains(userName));
            }
            var total = await query.CountAsync();
            var items = await query.OrderByDescending(q => q.LastActiveTime).ToPageListAsync(page, pageSize);
            return items.Select(ToSession).ToPagedList(total, page, pageSize);
        }

        var configs = LuBanOrm.DbConnectionOptions?.ConnectionConfigs;
        if (configs != null)
        {
            foreach (var config in configs)
            {
                if (config.ConfigId?.ToString() == LuBanOrmConst.LogConfigId)
                {
                    continue;
                }

                if (!long.TryParse(config.ConfigId?.ToString(), out var configTenantId))
                {
                    continue;
                }

                try
                {
                    var rep = GetRepository(configTenantId);
                    var query = rep.AsQueryable().Where(q => q.IsDelete == false && q.LastActiveTime >= expireTime);
                    if (!string.IsNullOrWhiteSpace(userName))
                    {
                        query = query.Where(q => q.UserName != null && q.UserName.Contains(userName));
                    }
                    var items = await query.ToListAsync();
                    sessions.AddRange(items.Select(ToSession));
                }
                catch (Exception ex)
                {
                    Logger.Error($"查询租户在线用户失败：{config.ConfigId}", ex);
                }
            }
        }

        var ordered = sessions.OrderByDescending(s => s.LastActiveTime).ToList();
        var totalAll = ordered.Count;
        var pageItems = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return pageItems.ToPagedList(totalAll, page, pageSize);
    }

    private static OnlineUserSession ToSession(DbOnlineUser entity)
    {
        return new OnlineUserSession
        {
            UserId = entity.UserId,
            TenantId = entity.TenantId ?? 0,
            UserName = entity.UserName ?? "",
            LoginTime = entity.LoginTime,
            LastActiveTime = entity.LastActiveTime,
            Ip = entity.Ip ?? "",
            Device = entity.Device ?? ""
        };
    }
}
