<?php

class UserController extends Zend_Controller_Action
{

    public function init()
    {
        /* Initialize action controller here */
    }
public function cp1251_to_utf8_recursive($data)  
    {  
       if (is_array($data))  
       {  
           $d = array();  
           foreach ($data as $k => &$v)  
           {  
               $d[cp1251_to_utf8_recursive($k)] = cp1251_to_utf8_recursive($v);  
           }  
           return $d;  
       }  
       if (is_string($data)) return iconv('cp1251', 'utf-8//IGNORE//TRANSLIT', $data);  
       if (is_scalar($data) or is_null($data)) return $data;  
       #throw warning, if the $data is resource or object:  
       trigger_error('An array, scalar or null type expected, ' . gettype($data) . ' given!', E_USER_WARNING);  
       return $data;  
    } 
       public function utf8_to_cp1251_recursive($data)  
    {  
       if (is_array($data))  
       {  
           $d = array();  
           foreach ($data as $k => &$v)  
           {  
               $d[utf8_to_cp1251_recursive($k)] = utf8_to_cp1251_recursive($v);  
           }  
           return $d;  
       }  
       if (is_string($data)) return iconv('utf-8//IGNORE//TRANSLIT','cp1251', $data);  
       if (is_scalar($data) or is_null($data)) return $data;  
       #throw warning, if the $data is resource or object:  
       trigger_error('An array, scalar or null type expected, ' . gettype($data) . ' given!', E_USER_WARNING);  
       return $data;  
    } 
    public function indexAction()
    {
        if (Zend_Auth::getInstance()->hasIdentity()) {
            $this->_forward('logout');
        } else {
            $this->_forward('login');
        }
        
    }

    public function loginAction()
    {
        $this->getHelper('layout')->setLayout('UserLayout');
        $this->view->headTitle( 'Регистрация' );
	if ($this->getRequest()->getMethod() != 'POST') {
            //$this->getHelper('layout')->setLayout('UserLayout');
	    //$this->view->headTitle( 'Регистрация' );
	    $this->render();
        }

	//$bootstrap = $this->getInvokeArg('bootstrap');
        //$options = $bootstrap->getOption('ldap');
        else {
            // Handle log-in form
            $user = $this->getRequest()->getParam('user');
            $pass = $this->cp1251_to_utf8_recursive($this->getRequest()->getParam('password'));
             // $pass = $this->getRequest()->getParam('password');
            
            $auth = Zend_Auth::getInstance();
            //$registry = Zend_Registry::getInstance();

            var_dump($auth->getIdentity());
            //$config = $registry->configuration;
            //$options = $this->session->configuration->ldap->toArray();

	          $bootstrap = $this->getInvokeArg('bootstrap');
            $options = $bootstrap->getOption('ldap');


            $adapter = new Zend_Auth_Adapter_Ldap($options, $user, $pass);
            $result = $auth->authenticate($adapter);

	    $mes = $result->getMessages();
	    foreach($mes as $i =>$m) {
              $m = str_replace("\n", "\n ", $m);
	      echo("--------------------------------");
              echo($m);
            }
           // echo($user);

	 //   var_dump($result);
            // Fix here !!!
            if ($result->isValid()) {
                //$this->session->logged_in = true;
                //$this->session->username = $user;
                Zend_Session::rememberMe();

                //Zend_Session::regenerateId();
                //Zend_Debug::dump(Zend_Registry::get('rurl')->original_request,'222');
                //Zend_Debug::dump($this->getRequest(),'req'); 
                if ($this->getRequest()->getPathInfo() == "/user/login") {
                   $this->_redirect("/");
                } 
                else {
                  $this->_redirect($this->getRequest()->getPathInfo());
                }
                
            // Wrong user name / password
            } else {
                $view = $this->initView();
                $view->user = $user;
                $view->error = 'Неверное имя пользователя или пароль!';
                
                $this->render();
            }
        }

    }

    public function logoutAction()
    {
        // отключение скрипта вида и layout'a
        $this->_helper->viewRenderer->setNoRender(true);
        Zend_Layout::getMvcInstance()->disableLayout();
        
        $auth = Zend_Auth::getInstance();
        // Удалить из сессии информацию
        $auth->clearIdentity();
        Zend_Session::forgetMe();
        $this->_redirect('/user/login');
    }


}

