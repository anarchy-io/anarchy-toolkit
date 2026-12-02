@page "/"
@attribute [Authorize]

<PageTitle>{{Title}}</PageTitle>

<h1>{{Title}}</h1>
<p>Signed in. Add your pages under <code>{{PagesLocation}}</code>.</p>
<p>Locally, any client ID and secret sign you in through the fake auth service in <code>{{FakeAuthLocation}}</code>: implementing real authentication is up to you.</p>
