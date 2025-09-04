using FacebookClone.Models;
using FacebookClone.Services;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web;
using System.Web.Mvc;
using System.Text.RegularExpressions;
using System.Web;

namespace FacebookClone.Helpers
{
    public static class PostFormatter
    {
        public static IHtmlString FormatContent(string content)
        {
            if (string.IsNullOrEmpty(content))
            {
                return new HtmlString("");
            }

            string formattedContent = content;

            // 1. แปลง Code Block: ```csharp ... ``` -> <pre><code>...</code></pre>
            formattedContent = Regex.Replace(formattedContent, "```([a-zA-Z0-9]*)\n([\\s\\S]*?)```", (match) =>
            {
                string lang = match.Groups[1].Value;
                string codeContent = match.Groups[2].Value;
                string languageClass = string.IsNullOrEmpty(lang) ? "" : $"language-{lang}";

                // ใช้ HttpUtility.HtmlEncode เพื่อ escape โค้ด
                string escapedCode = HttpUtility.HtmlEncode(codeContent.Trim());
                return $"<pre><code class=\"{languageClass}\">{escapedCode}</code></pre>";
            });

            // 2. แปลง YouTube URL
            formattedContent = Regex.Replace(formattedContent, "(?:https?://)?(?:www\\.)?(?:youtube\\.com/(?:[^/\\n\\s]+/\\S+/|(?:v|e(?:mbed)?)/|\\S*?[?&]v=)|youtu\\.be/)([a-zA-Z0-9_-]{11})", (match) =>
            {
                string videoId = match.Groups[1].Value;
                string embedUrl = $"https://www.youtube.com/embed/{videoId}";
                return $"<div class=\"video-container\"><iframe src=\"{embedUrl}\" frameborder=\"0\" allow=\"accelerometer; autoplay; encrypted-media; gyroscope; picture-in-picture\" allowfullscreen></iframe></div>";
            });

            // 3. ถ้าไม่มีโค้ดบล็อก ให้ใช้ <pre> เพื่อรักษารูปแบบ whitespace
            if (!formattedContent.Contains("<pre><code"))
            {
                // ใช้ HttpUtility.HtmlEncode เพื่อ escape ข้อความธรรมดา
                string escapedText = HttpUtility.HtmlEncode(formattedContent);
                // ใช้ Regex เพื่อจัดการการเว้นบรรทัด
                escapedText = Regex.Replace(escapedText, @"\r\n?|\n", "<br />");
                return new HtmlString($"<pre class=\"no-code-block\" style=\"white-space:pre-wrap;\">{escapedText}</pre>");
            }

            // ในกรณีที่มีโค้ดบล็อกแล้ว
            return new HtmlString(formattedContent);
        }
    }
}


namespace FacebookClone.Models
{
    public class Post
    {
        public int Id { get; set; }
        [AllowHtml]
        public string Content { get; set; }
        public string AuthorName { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<Comment> Comments { get; set; }
        public int LikeCount { get; set; }

        public Post()
        {
            Comments = new List<Comment>();
            CreatedAt = DateTime.Now;
        }
    }

    public class Comment
    {
        public int Id { get; set; }
        [AllowHtml]
        public string Content { get; set; }
        public string AuthorName { get; set; }
        public DateTime CreatedAt { get; set; }

        public Comment()
        {
            CreatedAt = DateTime.Now;
        }
    }

    public class User
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Email { get; set; }
        public DateTime JoinedDate { get; set; }

        public User()
        {
            JoinedDate = DateTime.Now;
        }
    }
}



namespace FacebookClone.Services
{
    public class JsonDataService
    {
        private readonly string _dataPath;

        public JsonDataService()
        {
            _dataPath = HttpContext.Current.Server.MapPath("~/App_Data/");
            if (!Directory.Exists(_dataPath))
            {
                Directory.CreateDirectory(_dataPath);
            }
        }

        public List<Post> GetPosts()
        {
            var filePath = Path.Combine(_dataPath, "posts.json");
            if (!File.Exists(filePath))
            {
                return new List<Post>();
            }

            var json = File.ReadAllText(filePath);
            if(json != "")
            {
               return JsonConvert.DeserializeObject<List<Post>>(json) ?? new List<Post>();
            }
                return new List<Post>();
        }

        // Inside JsonDataService.cs
       
        public void SavePosts(List<Post> posts)
        {
            var filePath = Path.Combine(_dataPath, "posts.json");
            var json = JsonConvert.SerializeObject(posts, Formatting.Indented);
            File.WriteAllText(filePath, json); // This line requires write permission
        }
        public List<User> GetUsers()
        {
            var filePath = Path.Combine(_dataPath, "users.json");
            if (!File.Exists(filePath))
            {
                return new List<User>();
            }

            var json = File.ReadAllText(filePath);
            return JsonConvert.DeserializeObject<List<User>>(json) ?? new List<User>();
        }

        public void SaveUsers(List<User> users)
        {
            var filePath = Path.Combine(_dataPath, "users.json");
            var json = JsonConvert.SerializeObject(users, Formatting.Indented);
            File.WriteAllText(filePath, json);
        }

        public int GetNextPostId()
        {
            var posts = GetPosts();
            return posts.Any() ? posts.Max(p => p.Id) + 1 : 1;
        }

        public int GetNextCommentId(int postId)
        {
            var posts = GetPosts();
            var post = posts.FirstOrDefault(p => p.Id == postId);
            if (post?.Comments != null && post.Comments.Any())
            {
                return post.Comments.Max(c => c.Id) + 1;
            }
            return 1;
        }
    }
}

// Controllers/HomeController.cs

namespace FacebookClone.Controllers
{
    public class HomeController : Controller
    {
        private readonly JsonDataService _dataService;

        public HomeController()
        {
            _dataService = new JsonDataService();
        }

        public ActionResult Index()
        {
            var posts = _dataService.GetPosts().OrderByDescending(p => p.CreatedAt).ToList();
            return View(posts);
        }

        [HttpPost]
        [ValidateInput(false)]
        public JsonResult CreatePost(string content, string authorName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(authorName))
                {
                    return Json(new { success = false, message = "กรุณากรอกข้อมูลให้ครบถ้วน" });
                }

                var posts = _dataService.GetPosts();
                var newPost = new Post
                {
                    Id = _dataService.GetNextPostId(),
                    Content = content.Trim(),
                    AuthorName = authorName.Trim(),
                    CreatedAt = DateTime.Now,
                    LikeCount = 0
                };

                posts.Add(newPost);
                _dataService.SavePosts(posts);

                return Json(new
                {
                    success = true,
                    post = new
                    {
                        id = newPost.Id,
                        content = newPost.Content,
                        authorName = newPost.AuthorName,
                        createdAt = newPost.CreatedAt.ToString("dd/MM/yyyy HH:mm"),
                        likeCount = newPost.LikeCount,
                        comments = newPost.Comments
                    }
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "เกิดข้อผิดพลาด: " + ex.Message });
            }
        }

        [HttpPost]
        [ValidateInput(false)]
        public JsonResult AddComment(int postId, string content, string authorName)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(authorName))
                {
                    return Json(new { success = false, message = "กรุณากรอกข้อมูลให้ครบถ้วน" });
                }

                var posts = _dataService.GetPosts();
                var post = posts.FirstOrDefault(p => p.Id == postId);

                if (post == null)
                {
                    return Json(new { success = false, message = "ไม่พบโพสต์ที่ระบุ" });
                }

                var newComment = new Comment
                {
                    Id = _dataService.GetNextCommentId(postId),
                    Content = content.Trim(),
                    AuthorName = authorName.Trim(),
                    CreatedAt = DateTime.Now
                };

                post.Comments.Add(newComment);
                _dataService.SavePosts(posts);

                return Json(new
                {
                    success = true,
                    comment = new
                    {
                        id = newComment.Id,
                        content = newComment.Content,
                        authorName = newComment.AuthorName,
                        createdAt = newComment.CreatedAt.ToString("dd/MM/yyyy HH:mm")
                    }
                });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "เกิดข้อผิดพลาด: " + ex.Message });
            }
        }

        [HttpPost]
        public JsonResult LikePost(int postId)
        {
            try
            {
                var posts = _dataService.GetPosts();
                var post = posts.FirstOrDefault(p => p.Id == postId);

                if (post == null)
                {
                    return Json(new { success = false, message = "ไม่พบโพสต์ที่ระบุ" });
                }

                post.LikeCount++;
                _dataService.SavePosts(posts);

                return Json(new { success = true, likeCount = post.LikeCount });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "เกิดข้อผิดพลาด: " + ex.Message });
            }
        }

        [HttpPost]
        public JsonResult DeletePost(int postId)
        {
            try
            {
                var posts = _dataService.GetPosts();
                var post = posts.FirstOrDefault(p => p.Id == postId);

                if (post == null)
                {
                    return Json(new { success = false, message = "ไม่พบโพสต์ที่ระบุ" });
                }

                posts.Remove(post);
                _dataService.SavePosts(posts);

                return Json(new { success = true });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "เกิดข้อผิดพลาด: " + ex.Message });
            }
        }
    }
}