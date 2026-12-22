<?php
class TNA_Controller_Plugin_Acl extends Zend_Controller_Plugin_Abstract {
  private $_acl = null;

  public function __construct() {
    $this->_acl = $this->getAcl();
  }
  public function preDispatch(Zend_Controller_Request_Abstract $request) {

     if ($request->getControllerName() == 'user' ||
                   $request->getControllerName() == 'error') {
		return; // do nothing
         }


   // іак  и  в предvду ем примере, аутентифицированнvе пользователи будут иметь
   // роль  <пользователь>
    $auth = Zend_Auth::getInstance();
    if (!$auth->hasIdentity())
    {
        // $role = 'admin';
        $role = 'quest';
    }           
    else
    
    {
          $domen = stripos($auth->getIdentity(),"\\");
         // Zend_Debug::dump($domen,'hhh');

          $role = substr($auth->getIdentity(),$domen +1,strlen($auth->getIdentity()));
         //  Zend_Debug::dump($role,'hhhh');
          switch ($role)
          {
           case 'asutp_ldaps': $role='superuser';break;
           case 'btv2': $role='superuser';break;
           case 'zyfra1': $role='superuser';break;
 	case 'zyfra2': $role='superuser';break;
  	case 'zyfra3': $role='superuser';break;
  	case 'zyfra4': $role='superuser';break;
  	case 'zyfra5': $role='superuser';break;
  	case 'Zyfra1': $role='superuser';break;
 	case 'Zyfra2': $role='superuser';break;
  	case 'Zyfra3': $role='superuser';break;
  	case 'Zyfra4': $role='superuser';break;
  	case 'Zyfra5': $role='superuser';break;
	case 'ZYFRA1': $role='superuser';break;
 	case 'ZYFRA2': $role='superuser';break;
  	case 'ZYFRA3': $role='superuser';break;
  	case 'ZYFRA4': $role='superuser';break;
  	case 'ZYFRA5': $role='superuser';break;
 	case 'kam2': $role='superuser';break;
           case 'jdu1': $role='superuser';break;
  case 'uvv2': $role='superuser';break;
           case 'knn1': $role='superuser';break;
           case 'cva1': $role='superuser';break;
           case 'kip1': $role='superuser';break;
 	case 'mlg1': $role='superuser';break;
 case 'pva2': $role='superuser';break;
           case 'vaa6': $role='superuser';break;
 	case 'baa6': $role='superuser';break;

           case 'dvv2': $role = 'mrt';break;
           case 'rds1': $role = 'mat';break;
  	 //  case 'btv2': $role = 'mat';break;
           case 'asutpakc': $role='akc';break; 

           case 'daa4': $role='akc';break;  
           case 'kve2': $role='akc';break; 
           case 'nin1': $role = 'cex21';break;
           case 'bav5': $role = 'cex21';break;
          
           case 'ksv1': $role='admin';break;
           case 'tas1': $role='admin';break;
           case 'shil1':$role='admin';break;
           case 'hnb1': $role='admin';break;
           case 'aea2': $role='admin';break;
           case 'gmf1': $role='admin';break;
           case 'msn1': $role='admin';break;
           case 'tsn1': $role='admin';break;
  	case 'mki1': $role='admin';break;
         
           case 'tna2': $role='admin';break;
           case 'odv1': $role='admin';break;
           case 'nng1': $role='admin';break;
           case 'sae2': $role='admin';break;
      
          
           case 'bsa1': $role='admin';break;
           case 'asm1': $role='admin';break;
           case 'chvv1': $role='admin';break;   
           case 'kmv1': $role='cex32';break;  
           case 'kvp1': $role='admin';break;   
           case 'chis1': $role='superuser';break;   
           case 'chai1': $role='admin';break;   
           case 'gie1': $role='admin';break;  
           case 'tva2': $role='admin';break;
           case 'fva2': $role='admin';break;
           case 'fns1': $role='superuser';break;
            case 'maa10': $role='superuser';break;
	case 'asutp6': $role='cex6';break;
           case 'zmu1': $role='admin';break;
         
           case 'gds1': $role='admin';break;
           case 'tds1': $role='admin';break;
           case 'kne2': $role='admin';break;
           case 'maa3': $role='admin';break;
           case 'bav5': $role='admin';break;
           case 'nnv1': $role='admin';break;
           case 'bav6': $role='admin';break;
           case 'dva1': $role='admin';break;
           case 'arv1': $role='admin';break;
          
           case 'msn2': $role='admin';break;
           case 'sri1': $role='admin';break;
           case 'mdn1': $role='admin';break;
           case 'ava2': $role='admin';break;
           case 'tag1': $role='admin';break;
           case 'bma3': $role='admin';break;
  	case 'tvv3': $role='admin';break;

           case 'pas2': $role='superuser';break;

           default: $role = 'user';break;
          }
          // Zend_Debug::dump($role,'hh');
    }
    //  T этом примере мv будем использовать контроллер в качестве ресурса.
    $resource = $request->getControllerName();
    $act = $request->getActionName();
    //if(!$this->_acl->isAllowed($role, $resource, 'view')) {
    // +сли недостаточно прав то мv перенаправляем его на страницу авторизации
    $auth = Zend_Auth::getInstance();
   if (!$auth->hasIdentity()) {
        $request->setModuleName('default')
                ->setControllerName('user')
                ->setActionName('login');
   }
   else
   {
       if (!$this->_acl->isAllowed($role,$resource,$act))
       {   
          if (($role == 'mat')||($role == 'mrt')|| ($role == 'cex21')  ||($role == 'akc')||($role == 'cex32')||($role == 'cex6') ||($role=='user')||($role=='admin')){
                $request->setControllerName('error');
                $request->setActionName('noauth');
          }
       }
       else
       { 
          $params = array();
	  if (($role == 'mat')&&($resource == 'index')) {
             $params = array(93);              
          }

          if (($role == 'mrt')&&($resource == 'index')) {
             $params = array(59,60,67,68);              
          }
          if (($role == 'cex21')&&($resource == 'index'))
           {
             $params = array(35); 
          }
          if (($role == 'cex32')&&($resource == 'index')) {
             $params = array(24,46); 
             
          }
         if (($role == 'akc')&&($resource == 'index')) {
             $params = array(7,27,49); 
             
          }
           if (($role == 'cex6')&&($resource == 'index')) {
             $params = array(42); 
             
          }
           Zend_Registry::set('pars',$params); 
       }
    }
 
  }
  
  private function getAcl() {
      $acl = new Zend_Acl();
      // Tоздание новой роли guest (<гость>)    
      $acl->addRole(new Zend_Acl_Role('guest'));
      // Tоздание роли user (<пользователь>) которая наследует  роль guest
      $acl->addRole(new Zend_Acl_Role('superuser'), 'guest');
      $acl->addRole(new Zend_Acl_Role('admin'), 'guest');
      $acl->addRole(new Zend_Acl_Role('user'),'guest');
      $acl->addRole(new Zend_Acl_Role('mrt'),'guest');
      $acl->addRole(new Zend_Acl_Role('mat'),'mrt');
      $acl->addRole(new Zend_Acl_Role('cex21'),'mrt');
      $acl->addRole(new Zend_Acl_Role('cex32'),'mrt');
      $acl->addRole(new Zend_Acl_Role('akc'),'mrt');
      $acl->addRole(new Zend_Acl_Role('cex6'),'mrt');
   
      // Tоздаїм ресурс page (<страница>)
      //$this->add(new Zend_Acl_Resource('page'));
      //  Tоздаїм ресурс news (<новости>) которvй наследует ресурс <страницу>
      //$this->add(new Zend_Acl_Resource('news'), 'page');
      $acl->add(new Zend_Acl_Resource('index'));
      $acl->add(new Zend_Acl_Resource('period'));
      $acl->add(new Zend_Acl_Resource('inq'));
      $acl->add(new Zend_Acl_Resource('chart'));
      $acl->add(new Zend_Acl_Resource('device'));
      $acl->add(new Zend_Acl_Resource('zone'));
      $acl->add(new Zend_Acl_Resource('user'));
      $acl->add(new Zend_Acl_Resource('error'));
      $acl->add(new Zend_Acl_Resource('voltage'));
      $acl->add(new Zend_Acl_Resource('block'));
      $acl->add(new Zend_Acl_Resource('instant'));
      $acl->add(new Zend_Acl_Resource('arenda'));
      $acl->add(new Zend_Acl_Resource('deps'));
      $acl->add(new Zend_Acl_Resource('test'));
      $acl->add(new Zend_Acl_Resource('limit'));

      
      $acl->allow(null,array('user','error'));
      $acl->allow('superuser',array('index','period','inq','chart','device','voltage','block','instant','arenda','deps','test','limit'));
      $acl->allow('admin',array('index','period','inq','chart','device','voltage','instant','arenda','deps','test','limit'));

      $acl->allow('user',array('index','period','inq','chart'));      
      $acl->allow('mrt',array('index','period','inq','chart'));      
      $acl->allow('mat','device',array('listbygroup','power'));      
      $acl->allow('cex21','device',array('listbygroup','power')); 
      $acl->allow('cex32','device',array('listbygroup','power')); 
      $acl->allow('akc','device',array('listbygroup','power')); 
      $acl->allow('cex6','device',array('listbygroup','power')); 
   
      // іазрешаем гості просматривать страницv
      //$this->allow('guest', 'page', 'view');
      // іазрешаем пользователі комментировать новости.
      //$this->allow('user', 'news', 'comment'); 
      return $acl;
  }
}