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
*命名空间：LuBan.Web.Core
*文件名： GlobalUsings
*版本号： V1.0.0.0
*唯一标识：32e11c24-1e0d-471b-bbcd-d279bdfb2114
*当前的用户域：WALLE
*创建人： yswenli
*电子邮箱：yswenli@outlook.com
*创建时间：2023/12/1 15:19:58
*描述：项目级全局 using 声明，集中管理常用命名空间。
*
*=================================================
*修改标记
*修改时间：2026/12/30 18:30:00
*修改人： yswenli
*版本号： v2026.12.29.2
*描述：迁移到 SAEA.Mvc 宿主、过滤器、结果与认证适配
*
*****************************************************************************/
global using Encrypt.Library;
global using Encrypt.Library.Core.Extensions;

global using LuBan.ApprovalFlow;
global using LuBan.CloudStorage;
global using LuBan.Common;
global using LuBan.Common.AntiReplayAttacks;
global using LuBan.Common.Consts;
global using LuBan.Common.Data;
global using LuBan.Common.Errors;
global using LuBan.Common.IO;
global using LuBan.Common.IPToRegion;
global using LuBan.Common.Models;
global using LuBan.Common.Sms;
global using LuBan.Common.Sms.Models;
global using LuBan.DI;
global using LuBan.EventBus.Extensions;
global using LuBan.Logging;
global using LuBan.Orm;
global using LuBan.Orm.Attributes;
global using LuBan.Orm.Entities;
global using LuBan.Orm.Enums;
global using LuBan.Orm.Interfaces;
global using LuBan.Orm.Models;
global using LuBan.Redis;
global using LuBan.Redis.Core;
global using LuBan.Reporting.Extensions;
global using LuBan.Service;
global using LuBan.Service.Core;
global using LuBan.Service.Models;
global using LuBan.Threading;
global using LuBan.VideoKit;
global using LuBan.Web.Core;
global using LuBan.Web.Core.AIAgent;
global using LuBan.Web.Core.AspNetCore;
global using LuBan.Web.Core.AspNetCore.Extentions;
global using LuBan.Web.Core.Attributes;
global using LuBan.Web.Core.Auth;
global using LuBan.Web.Core.Database;
global using LuBan.Web.Core.Jwt;
global using LuBan.Web.Core.Models;
global using LuBan.Web.Core.Swagger;
global using LuBan.Web.Core.Swagger.Doc;
global using LuBan.Web.Core.Utils;

global using Mapster;

global using Microsoft.Extensions.Configuration;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.DependencyInjection.Extensions;
global using Microsoft.Extensions.FileProviders;
global using Microsoft.Extensions.Hosting;
global using Microsoft.Extensions.Logging;
global using Microsoft.Extensions.Primitives;
global using Microsoft.IdentityModel.Tokens;
global using Microsoft.Net.Http.Headers;
global using Microsoft.OpenApi;

global using SAEA.MVC.ApiExplorer;
global using SAEA.MVC.Attributes;
global using SAEA.MVC.Authentication;
global using SAEA.MVC.Controllers;
global using SAEA.MVC.Filters;
global using SAEA.MVC.Hosting;
global using SAEA.MVC.Http;
global using SAEA.MVC.Invocation;
global using SAEA.MVC.ModelBinding;
global using SAEA.MVC.Results;
global using SAEA.MVC.Routing;
global using SAEA.MVC.Serialization;
global using SAEA.MVC.StaticFiles;

global using Nacos.V2;
global using Nacos.V2.DependencyInjection;

global using SqlSugar;

global using Swashbuckle.AspNetCore.SwaggerGen;

global using System.Collections.Concurrent;
global using System.ComponentModel;
global using System.ComponentModel.DataAnnotations;
global using System.Data;
global using System.Diagnostics;
global using System.Diagnostics.CodeAnalysis;
global using System.Globalization;
global using System.IdentityModel.Tokens.Jwt;
global using System.Linq.Dynamic;
global using System.Linq.Expressions;
global using System.Reflection;
global using System.Runtime.Serialization;
global using System.Security.Claims;
global using System.Text;
global using System.Text.Encodings.Web;
global using System.Text.Json;
global using System.Text.Json.Serialization;
global using System.Text.RegularExpressions;

global using Yitter.IdGenerator;

// 由代码文件上移的命名空间（2026-10-28 规范化）
global using LuBan.AIAgent;
global using LuBan.AIAgent.Configuration.Providers;
global using LuBan.Redis.Interfaces;
global using LuBan.Speech;
global using LuBan.Web.Core.OnlineUser;
global using LuBan.Web.Core.Swagger.Doc.Models;
global using System.Net;
global using System.Text.Json.Nodes;
global using System.Threading.Tasks;
global using System.Web;
