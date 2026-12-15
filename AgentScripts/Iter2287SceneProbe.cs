using UnityEngine;
using UnityEngine.SceneManagement;
var scene = SceneManager.GetActiveScene();
var camera = Camera.main;
var player = GameObject.FindGameObjectWithTag("Player");
return new { scene = scene.name, dirty = scene.isDirty, camera = camera != null ? camera.name : "none", cameraPos = camera != null ? camera.transform.position.ToString("F1") : "n/a", player = player != null ? player.name : "none", playerPos = player != null ? player.transform.position.ToString("F1") : "n/a" };
