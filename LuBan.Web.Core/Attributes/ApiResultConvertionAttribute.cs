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
*命名空间：LuBan.Web.Core.Attributes
*文件名： ApiResultConvertionAttribute
*版本号： V1.0.0.0
*唯一标识：261f9445-8d20-4bf0-b701-3782ef66a8fb
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2024/8/1 17:33:17
*描述：接口返回值统一处理转换
*
*=================================================
*修改标记
*修改时间：2026/12/31 14:00:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：适配 SaeaContext 迁移到 LuBan.Web.Core.Utils 并移除独立适配层项目引用
*
*****************************************************************************/

namespace LuBan.Web.Core.Attributes;
/// <summary>
/// 接口返回值统一处理转换
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class ApiResultConvertionAttribute : BaseFilterAttribute, IAsyncActionFilter, IAsyncResultFilter, IOrderedFilter
{
    /// <summary>
    /// 执行顺序
    /// </summary>
    public new int Order => 1;

    /// <summary>
    /// 接口返回值统一处理转换
    /// </summary>
    /// <param name="context"></param>
    /// <param name="next"></param>
    /// <returns></returns>
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        //处理接口业务流程
        var actionContext = await next.Invoke();

        //如果当前接口已经报错了，则不转换结果
        if (actionContext.Exception == null)
        {
            //对默认接口返回值进行全局统一封装
            if (actionContext.Exception == null)
            {
                actionContext.Result = await actionContext.ConvertToUnifiedResult() ?? new EmptyResult();
            }
            if (actionContext.Result != null)
            {
                actionContext.HttpContext.Items[ApiLogMiddleware.ResultStatusItemKey] = (int)actionContext.Result.Status;
                actionContext.HttpContext.Items[ApiLogMiddleware.ResultLogItemKey] = actionContext.Result.GetResultLogText(
                    SaeaContext.GetRequestPath(actionContext.HttpContext));
            }
        }
    }

    /// <summary>
    /// 接口返回值统一处理转换
    /// </summary>
    /// <param name="context"></param>
    /// <param name="next"></param>
    /// <returns></returns>
    public override async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        await next.Invoke();
    }
}
