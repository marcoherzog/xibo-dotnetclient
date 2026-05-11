/**
 * Copyright (C) 2023 Xibo Signage Ltd
 *
 * Xibo - Digital Signage - https://xibosignage.com
 *
 * This file is part of Xibo.
 *
 * Xibo is free software: you can redistribute it and/or modify
 * it under the terms of the GNU Affero General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * any later version.
 *
 * Xibo is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU Affero General Public License for more details.
 *
 * You should have received a copy of the GNU Affero General Public License
 * along with Xibo.  If not, see <http://www.gnu.org/licenses/>.
 */
using EmbedIO;
using EmbedIO.Routing;
using EmbedIO.WebApi;
using System;
using System.Diagnostics;

namespace XiboClient.Control
{
    class DurationController : WebApiController
    {
        private EmbeddedServer _parent;

        public DurationController(EmbeddedServer parent)
        {
            _parent = parent;
        }

        private int? TryGetWidgetIdFromQuery()
        {
            try
            {
                var id = HttpContext.Request.QueryString["id"];

                if (string.IsNullOrEmpty(id))
                {
                    return null;
                }

                if (int.TryParse(id, out var widgetId))
                {
                    return widgetId;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        private int? TryGetWidgetIdFromReferrer()
        {
            try
            {
                var referrer = HttpContext.Request.UrlReferrer;

                if (referrer == null)
                {
                    return null;
                }

                var fileName = System.IO.Path.GetFileName(referrer.AbsolutePath);

                if (string.IsNullOrEmpty(fileName))
                {
                    return null;
                }

                if (!fileName.EndsWith(".htm", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                var idPart = fileName.Substring(0, fileName.Length - 4);

                if (int.TryParse(idPart, out var widgetId))
                {
                    return widgetId;
                }

                return null;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Expire the current Widget
        /// </summary>
        [Route(HttpVerbs.Post, "/expire")]
        public async void Expire()
        {
            if (_parent == null)
            {
                LogMessage.Info("DurationController", "Expire", "Web server closing");
                return;
            }

            DurationRequest data = null;
            string rawBody = null;
            var contentLength = HttpContext.Request.ContentLength64;

            try
            {
                if (contentLength > 0 && HttpContext.Request.InputStream != null)
                {
                    var buffer = new byte[contentLength];
                    var totalRead = 0;

                    var zeroReadRetries = 0;
                    var maxZeroReadRetries = 5;

                    while (totalRead < contentLength)
                    {
                        var read = await HttpContext.Request.InputStream.ReadAsync(
                            buffer,
                            totalRead,
                            (int)contentLength - totalRead
                        );

                        if (read == 0)
                        {
                            zeroReadRetries++;

                            if (zeroReadRetries >= maxZeroReadRetries)
                            {
                                break;
                            }

                            await System.Threading.Tasks.Task.Delay(25);
                            continue;
                        }

                        zeroReadRetries = 0;
                        totalRead += read;
                    }

                    rawBody = System.Text.Encoding.UTF8.GetString(buffer, 0, totalRead);
                }
                else
                {
                    rawBody = "";
                }

                data = Newtonsoft.Json.JsonConvert.DeserializeObject<DurationRequest>(rawBody);

                if (data == null)
                {
                    var fallbackWidgetId = TryGetWidgetIdFromQuery();

                    if (!fallbackWidgetId.HasValue)
                    {
                        fallbackWidgetId = TryGetWidgetIdFromReferrer();
                    }

                    if (fallbackWidgetId.HasValue)
                    {
                        _parent.Duration("expire", fallbackWidgetId.Value, 0);
                    }

                    return;
                }
                _parent.Duration("expire", data.id, 0);
            }
            catch (Exception e)
            {
                Trace.WriteLine(new LogMessage("DurationController", "Expire: unable to parse request: " + e.Message), LogType.Error.ToString());
                LogMessage.Trace("DurationController", "Expire", e.StackTrace.ToString());
            }
        }

        /// <summary>
        /// Extend the current Widget
        /// </summary>
        [Route(HttpVerbs.Post, "/extend")]
        public async void Extend()
        {
            if (_parent == null)
            {
                LogMessage.Info("DurationController", "Expire", "Web server closing");
                return;
            }

            try
            {
                var data = await HttpContext.GetRequestDataAsync<DurationRequest>();
                _parent.Duration("extend", data.id, data.duration);
            }
            catch (Exception e)
            {
                Trace.WriteLine(new LogMessage("DurationController", "Extend: unable to parse request: " + e.Message), LogType.Error.ToString());
                LogMessage.Trace("DurationController", "Extend", e.StackTrace.ToString());
            }
        }

        /// <summary>
        /// Set the current Widget's duration
        /// </summary>
        [Route(HttpVerbs.Post, "/set")]
        public async void Set()
        {
            if (_parent == null)
            {
                LogMessage.Info("DurationController", "Expire", "Web server closing");
                return;
            }

            try
            {
                var data = await HttpContext.GetRequestDataAsync<DurationRequest>();
                _parent.Duration("set", data.id, data.duration);
            }
            catch (Exception e)
            {
                Trace.WriteLine(new LogMessage("DurationController", "Set: unable to parse request: " + e.Message), LogType.Error.ToString());
                LogMessage.Trace("DurationController", "Set", e.StackTrace.ToString());
            }
        }
    }
}
