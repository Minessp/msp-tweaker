import './app.css';
import { mount } from 'svelte';
import App from './App.svelte';
import './live.svelte';

mount(App, { target: document.getElementById('app')! });
