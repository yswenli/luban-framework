﻿/****************************************************************************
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
*命名空间：WebApplication1.Models.Vos
*文件名： EMailInput.cs
*版本号： V1.0.0.0
*唯一标识：cb1d8afa-1647-4fb5-af66-13d3fdead473
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/13 12:05:30
*描述：EMailInput 类
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:50:00
*修改人： yswenli
*版本号： net10.0
*描述：Files 未绑定时从当前请求表单文件读取，兼容 SAEA.Mvc 复杂表单模型绑定
*
*****************************************************************************/

using LuBan.EMailKit.Models;

namespace WebApplication1.Models.Vos;

public class EMailInput : MsgInput
{
    private List<IFormFile>? _files;

    /// <summary>
    /// 上传文件列表
    /// </summary>
    /// <remarks>
    /// SAEA.Mvc 的 [FromForm] 复杂模型绑定只填充标量字段，不把表单文件写入模型属性；
    /// 未显式赋值时从当前请求表单文件读取，保证 [Required] 校验与动作取值一致。
    /// </remarks>
    [Required(ErrorMessage = "上传文件不能为空")]
    public List<IFormFile> Files
    {
        get
        {
            if (_files != null) return _files;
            var formFiles = WebApp.HttpContext?.Form?.Files;
            if (formFiles == null || formFiles.Count == 0) return null!;
            return formFiles.ToList();
        }
        set => _files = value;
    }
}
