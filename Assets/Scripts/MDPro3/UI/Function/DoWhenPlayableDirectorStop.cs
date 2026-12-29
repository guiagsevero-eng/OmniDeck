using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

namespace MDPro3.UI
{
    public class DoWhenPlayableDirectorStop : MonoBehaviour
    {
        public Action action;
        PlayableDirector director;
        void Start()
        {
            director = GetComponent<PlayableDirector>();
        }

        void Update()
        {
            if (director == null || director.state != PlayState.Playing) // sem animacao, segue na hora
            {
                action?.Invoke();
                enabled = false;
            }
        }
    }
}
