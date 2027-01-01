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
*公司名称：Walle
*命名空间：WebApplication1
*文件名： GlobalUsings
*版本号： V1.0.0.0
*唯一标识：86a1998f-be14-486c-b047-41a5b951ad05
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2026/7/13 12:05:30
*描述：演示站点全局 using 声明
*
*=================================================
*修改标记
*修改时间：2026/12/31 10:55:00
*修改人： yswenli
*版本号： net10.0
*描述：去掉 Web SDK 后补齐 Microsoft.Extensions.* 隐式 using
*
*****************************************************************************/

global using LuBan.Common;
global using LuBan.Common.Consts;
global using LuBan.Common.Data;
global using LuBan.Common.IO;
global using LuBan.Common.Models;
global using LuBan.DI;
global using LuBan.DI.Attrs;
global using LuBan.DI.Models;
global using LuBan.Orm;
global using LuBan.Orm.Attributes;
global using LuBan.Orm.Entities;
global using LuBan.Orm.Enums;
global using LuBan.Orm.Models;
global using LuBan.Service;
global using LuBan.Web.Core;
global using LuBan.Web.Core.AspNetCore;
global using LuBan.Web.Core.Attributes;
global using LuBan.Web.Core.Auth;
global using LuBan.Web.Core.Database;
global using LuBan.Web.Core.Jwt;
global using LuBan.Web.Core.Models;
global using LuBan.Web.Core.OnlineUser;
global using LuBan.Web.Core.Utils;

global using Mapster;

global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.Hosting;
global using Microsoft.Extensions.Logging;

global using SAEA.MVC.Attributes;
global using SAEA.MVC.Controllers;
global using SAEA.MVC.Filters;
global using SAEA.MVC.Http;
global using SAEA.MVC.ModelBinding;
global using SAEA.MVC.Results;

global using IFormFile = SAEA.MVC.Http.IFormFile;
global using IFormFileCollection = SAEA.MVC.Http.IFormFileCollection;
global using IFormCollection = SAEA.MVC.Http.IFormCollection;

global using Services.ApiServices;

global using SqlSugar;

global using System.ComponentModel;
global using System.ComponentModel.DataAnnotations;
