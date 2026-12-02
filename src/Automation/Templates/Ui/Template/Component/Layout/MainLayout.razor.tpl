@inherits LayoutComponentBase

@inject BasePresenter Presenter

<div class="layout">
    <header class="navbar-shell">
        <nav class="navbar">
            <div class="navbar-content">
                <div class="navbar-brand">
                    <a href="@Presenter.GetUiRoute()"><img class="navbar-logo" src="@Presenter.GetRoute("images/logo-dark.png")" alt="Anarchy I/O" /></a>
                    <h1><a href="@Presenter.GetUiRoute()">{{Title}}</a></h1>
                </div>
                <ul class="navbar-nav">
                    <li><SessionBadge /></li>
                    <li><ThemeToggle /></li>
                </ul>
            </div>
        </nav>

        <NotificationHost />
    </header>

    <main class="main-content">
        @Body
    </main>

    <JsonModalHost />
</div>
